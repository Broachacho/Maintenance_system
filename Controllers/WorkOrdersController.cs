using System.ComponentModel.DataAnnotations;
using DwccWorkOrderSystem.Data;
using DwccWorkOrderSystem.Services;
using DwccWorkOrderSystem.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace DwccWorkOrderSystem.Controllers
{
    public class WorkOrdersController : Controller
    {
        private const int PageSize = 10;
        private const int RequesterPageSize = 5;
        private const int FeedbackPageSize = 5;
        private readonly IWorkOrderService _workOrders;
        private readonly AppDbContext _context;

        public WorkOrdersController(IWorkOrderService workOrders, AppDbContext context)
        {
            _workOrders = workOrders;
            _context = context;
        }

        public async Task<IActionResult> Index(WorkOrderFilter filter)
        {
            var user = User.ToCurrentUser();
            if (user.Role == Models.UserRole.Requester)
            {
                return RedirectToAction("Index", "Home", new
                {
                    search = filter.Search,
                    status = filter.Status,
                    priority = filter.Priority,
                    overdue = filter.Overdue,
                    page = Math.Max(1, filter.Page)
                });
            }

            if (filter.Page < 1) filter.Page = 1;
            var pageSize = user.Role == Models.UserRole.Requester ? RequesterPageSize : PageSize;
            var (items, total) = await _workOrders.SearchAsync(user, filter, pageSize);
            var statusCounts = user.Role == Models.UserRole.Requester
                ? await _workOrders.GetStatusCountsAsync(user)
                : new Dictionary<Models.WorkOrderStatus, int>();
            var staffTaskSummary = user.Role == Models.UserRole.Staff && filter.Mine
                ? await _workOrders.GetStaffTaskSummaryAsync(user)
                : null;
            return View(new WorkOrderListViewModel
            {
                Items = items,
                Categories = user.Role == Models.UserRole.Admin
                    ? await _context.Categories.AsNoTracking()
                        .Where(c => c.IsActive || (filter.CategoryId.HasValue && c.Id == filter.CategoryId.Value))
                        .OrderBy(c => c.Name)
                        .ToListAsync()
                    : new List<Models.Category>(),
                Filter = filter,
                StatusCounts = statusCounts,
                StaffTaskSummary = staffTaskSummary,
                AllCount = statusCounts.Values.Sum(),
                Total = total,
                TotalPages = (int)Math.Ceiling(total / (double)pageSize)
            });
        }

        [HttpGet, Authorize(Roles = "Requester")]
        public async Task<IActionResult> Feedback(string? search, int? rating, string? sort = "newest", int page = 1)
        {
            if (page < 1) page = 1;
            if (rating is < 1 or > 5) rating = null;
            var sortOrder = string.Equals(sort, "oldest", StringComparison.OrdinalIgnoreCase)
                ? "oldest"
                : "newest";
            search = string.IsNullOrWhiteSpace(search) ? null : search.Trim();
            var user = User.ToCurrentUser();
            var completedOrders = _context.WorkOrders.AsNoTracking()
                .Where(w => w.RequesterId == user.Id && w.Status == Models.WorkOrderStatus.Completed);

            var feedbackQuery = _context.Feedbacks.AsNoTracking()
                .Where(f => f.WorkOrder != null
                    && f.WorkOrder.RequesterId == user.Id
                    && f.WorkOrder.Status == Models.WorkOrderStatus.Completed);
            var feedbackCount = await feedbackQuery.CountAsync();
            var averageRating = await feedbackQuery
                .Select(f => (double?)f.Rating)
                .AverageAsync();
            var pendingFeedbackCount = await completedOrders.CountAsync(w => w.Feedback == null);
            var pendingFeedback = await completedOrders
                .Where(w => w.Feedback == null)
                .OrderByDescending(w => w.CompletedAt)
                .ThenByDescending(w => w.Id)
                .Select(w => new PendingFeedbackItem(
                    w.Id,
                    w.Number,
                    w.Title,
                    w.Location == null ? "" : w.Location.Name,
                    w.RoomArea,
                    w.AssignedStaff == null ? "Not assigned" : w.AssignedStaff.FullName,
                    w.CompletedAt))
                .ToListAsync();

            if (rating.HasValue)
            {
                feedbackQuery = feedbackQuery.Where(f => f.Rating == rating.Value);
            }
            if (search != null)
            {
                feedbackQuery = feedbackQuery.Where(f =>
                    f.WorkOrder!.Number.Contains(search)
                    || f.WorkOrder.Title.Contains(search)
                    || (f.Comment != null && f.Comment.Contains(search)));
            }

            var totalHistoryCount = await feedbackQuery.CountAsync();
            var totalPages = (int)Math.Ceiling(totalHistoryCount / (double)FeedbackPageSize);
            if (totalPages > 0 && page > totalPages) page = totalPages;
            var historyQuery = sortOrder == "oldest"
                ? feedbackQuery.OrderBy(f => f.WorkOrder!.CompletedAt).ThenBy(f => f.WorkOrderId)
                : feedbackQuery.OrderByDescending(f => f.WorkOrder!.CompletedAt).ThenByDescending(f => f.WorkOrderId);
            var feedbackHistory = await historyQuery
                .Skip((page - 1) * FeedbackPageSize)
                .Take(FeedbackPageSize)
                .Select(f => new FeedbackHistoryItem(
                    f.WorkOrderId,
                    f.WorkOrder!.Number,
                    f.WorkOrder.Title,
                    f.WorkOrder.CompletedAt,
                    f.WorkOrder.AssignedStaff == null ? "Not assigned" : f.WorkOrder.AssignedStaff.FullName,
                    f.Rating,
                    f.Comment))
                .ToListAsync();

            return View(new FeedbackRatingsViewModel
            {
                AverageRating = averageRating,
                FeedbackCount = feedbackCount,
                PendingFeedbackCount = pendingFeedbackCount,
                PendingFeedback = pendingFeedback,
                FeedbackHistory = feedbackHistory,
                Search = search,
                RatingFilter = rating,
                SortOrder = sortOrder,
                Page = page,
                TotalPages = totalPages,
                TotalHistoryCount = totalHistoryCount
            });
        }

        public async Task<IActionResult> Details(int id)
        {
            var order = await _workOrders.GetAsync(id, User.ToCurrentUser());
            return order == null ? NotFound() : View(order);
        }

        // Printable job slip
        public async Task<IActionResult> JobSlip(int id)
        {
            var order = await _workOrders.GetAsync(id, User.ToCurrentUser());
            return order == null ? NotFound() : View(order);
        }

        // ----- Requester -----

        [HttpGet, Authorize(Roles = "Requester,Admin")]
        public async Task<IActionResult> Create()
        {
            var model = new WorkOrderFormViewModel();
            await FillListsAsync(model);
            return View(model);
        }

        [HttpPost, Authorize(Roles = "Requester,Admin")]
        public async Task<IActionResult> Create(WorkOrderFormViewModel model)
        {
            await ValidateLookupsAsync(model, null);
            if (ModelState.IsValid && !model.ConfirmDuplicate)
            {
                model.Duplicates = await _workOrders.FindDuplicatesAsync(model);
            }
            if (!ModelState.IsValid || model.Duplicates.Count > 0)
            {
                await FillListsAsync(model);
                return View(model);
            }

            var order = await _workOrders.CreateAsync(model, User.ToCurrentUser());
            TempData["SuccessMessage"] = $"Request submitted as {order.Number}.";
            return RedirectToAction(nameof(Details), new { id = order.Id });
        }

        [HttpGet, Authorize(Roles = "Requester")]
        public async Task<IActionResult> Edit(int id)
        {
            var order = await _workOrders.GetAsync(id, User.ToCurrentUser());
            if (order == null) return NotFound();
            if (order.Status != Models.WorkOrderStatus.Pending)
            {
                TempData["ErrorMessage"] = "Only pending requests can be edited.";
                return RedirectToAction(nameof(Details), new { id });
            }

            var model = new WorkOrderFormViewModel
            {
                Id = order.Id,
                Version = order.Version,
                WorkOrderNumber = order.Number,
                Title = order.Title,
                Description = order.Description,
                CategoryId = order.CategoryId,
                LocationId = order.LocationId,
                RoomArea = order.RoomArea,
                Priority = order.Priority
            };
            await FillListsAsync(model);
            return View(model);
        }

        [HttpPost, Authorize(Roles = "Requester")]
        public async Task<IActionResult> Edit(int id, WorkOrderFormViewModel model)
        {
            if (id != model.Id) return BadRequest();
            var order = await _workOrders.GetAsync(id, User.ToCurrentUser());
            if (order == null) return NotFound();
            model.WorkOrderNumber = order.Number;

            await ValidateLookupsAsync(model, order);
            if (!ModelState.IsValid)
            {
                await FillListsAsync(model);
                return View(model);
            }
            return Result(id, await _workOrders.UpdateAsync(id, model, User.ToCurrentUser()), "Request updated.");
        }

        [HttpPost, Authorize(Roles = "Requester")]
        public async Task<IActionResult> Cancel(int id) =>
            Result(id, await _workOrders.CancelAsync(id, User.ToCurrentUser()), "Request cancelled.");

        [HttpPost, Authorize(Roles = "Requester")]
        public async Task<IActionResult> Rate(
            int id, [Range(1, 5)] int rating, [StringLength(500)] string? comment, string? returnUrl)
        {
            var error = !ModelState.IsValid
                ? "Choose a rating from 1 to 5 (comment up to 500 characters)."
                : await _workOrders.RateAsync(id, rating, comment, User.ToCurrentUser());

            if (Url.IsLocalUrl(returnUrl))
            {
                if (error == null) TempData["SuccessMessage"] = "Thank you for your feedback.";
                else TempData["ErrorMessage"] = error;
                return LocalRedirect(returnUrl!);
            }

            return Result(id, error, "Thank you for your feedback.");
        }

        // ----- Maintenance staff -----

        [HttpPost, Authorize(Roles = "Staff")]
        public async Task<IActionResult> Accept(int id, DateTime? targetDate, [StringLength(500)] string? remarks)
        {
            if (!ModelState.IsValid || targetDate == null)
                return Result(id, "Set a target completion date (remarks up to 500 characters).", "");
            return Result(id, await _workOrders.AcceptAsync(id, targetDate.Value, remarks, User.ToCurrentUser()),
                "Work order accepted.");
        }

        [HttpPost, Authorize(Roles = "Staff")]
        public async Task<IActionResult> Start(int id) =>
            Result(id, await _workOrders.StartAsync(id, User.ToCurrentUser()), "Job started.");

        [HttpPost, Authorize(Roles = "Staff")]
        public async Task<IActionResult> Progress(int id, [Required, StringLength(500)] string note)
        {
            if (!ModelState.IsValid) return Result(id, "Enter a progress note of up to 500 characters.", "");
            return Result(id, await _workOrders.AddProgressAsync(id, note, User.ToCurrentUser()),
                "Progress note posted.");
        }

        [HttpPost, Authorize(Roles = "Staff")]
        public async Task<IActionResult> Complete(int id,
            [Required, StringLength(900)] string remarks, int? hours, int? minutes)
        {
            var remarksError = string.IsNullOrWhiteSpace(remarks)
                ? "Completion remarks are required."
                : remarks.Length > 900 ? "Completion remarks cannot exceed 900 characters." : null;
            var hoursError = hours is null or < 0 or > 1000
                ? "Enter hours from 0 to 1,000."
                : null;
            var minutesError = minutes is null or < 0 or > 59
                ? "Enter minutes from 0 to 59."
                : null;
            string? durationError = null;

            if (hoursError == null && minutesError == null)
            {
                var totalHours = hours!.Value + minutes!.Value / 60m;
                if (totalHours <= 0)
                    durationError = "Enter a duration greater than 0 minutes.";
                else if (totalHours > 1000m)
                    durationError = "The total duration cannot exceed 1,000 hours.";
            }

            if (remarksError != null || hoursError != null || minutesError != null || durationError != null)
            {
                TempData["CompletionRemarksValue"] = remarks ?? string.Empty;
                TempData["CompletionHoursValue"] = hours?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "0";
                TempData["CompletionMinutesValue"] = minutes?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "0";
                if (remarksError != null) TempData["CompletionRemarksError"] = remarksError;
                if (hoursError != null) TempData["CompletionHoursError"] = hoursError;
                if (minutesError != null) TempData["CompletionMinutesError"] = minutesError;
                if (durationError != null) TempData["CompletionDurationError"] = durationError;
                return RedirectToAction(nameof(Details), new { id });
            }

            var hoursSpent = hours!.Value + minutes!.Value / 60m;
            return Result(id, await _workOrders.CompleteAsync(id, remarks, hoursSpent, User.ToCurrentUser()),
                "Work order completed.");
        }

        // ----- helpers -----

        private IActionResult Result(int id, string? error, string success)
        {
            if (error == null) TempData["SuccessMessage"] = success;
            else TempData["ErrorMessage"] = error;
            return RedirectToAction(nameof(Details), new { id });
        }

        // The chosen category and location must exist and be active (or already be on this order).
        private async Task ValidateLookupsAsync(WorkOrderFormViewModel model, Models.WorkOrder? existing)
        {
            if (model.CategoryId.HasValue && model.CategoryId != existing?.CategoryId &&
                !await _context.Categories.AnyAsync(c => c.Id == model.CategoryId && c.IsActive))
            {
                ModelState.AddModelError(nameof(model.CategoryId), "Choose a category from the list.");
            }
            if (model.LocationId.HasValue && model.LocationId != existing?.LocationId &&
                !await _context.Locations.AnyAsync(l => l.Id == model.LocationId && l.IsActive))
            {
                ModelState.AddModelError(nameof(model.LocationId), "Choose a location from the list.");
            }
        }

        private async Task FillListsAsync(WorkOrderFormViewModel model)
        {
            var categoryId = model.CategoryId ?? 0;
            var locationId = model.LocationId ?? 0;
            model.Categories = (await _context.Categories
                    .Where(c => c.IsActive || c.Id == categoryId).OrderBy(c => c.Name).ToListAsync())
                .Select(c => new SelectListItem(c.Name, c.Id.ToString())).ToList();
            model.Locations = (await _context.Locations
                    .Where(l => l.IsActive || l.Id == locationId).OrderBy(l => l.Name).ToListAsync())
                .Select(l => new SelectListItem(l.Name, l.Id.ToString())).ToList();
        }
    }
}
