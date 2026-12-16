using DwccWorkOrderSystem.Data;
using DwccWorkOrderSystem.Models;
using DwccWorkOrderSystem.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace DwccWorkOrderSystem.Services
{
    public class WorkOrderService : IWorkOrderService
    {
        private const string NotFoundMessage = "Work order not found.";
        private const string ChangedMessage =
            "This work order was just changed by someone else. Please review it and try again.";

        private readonly AppDbContext _context;
        private readonly IAuditService _audit;

        public WorkOrderService(AppDbContext context, IAuditService audit)
        {
            _context = context;
            _audit = audit;
        }

        // Requesters only ever see their own requests. Staff and Admin see all.
        private IQueryable<WorkOrder> VisibleTo(CurrentUser user)
        {
            IQueryable<WorkOrder> query = _context.WorkOrders;
            if (user.Role == UserRole.Requester)
            {
                query = query.Where(w => w.RequesterId == user.Id);
            }
            return query;
        }

        private static IQueryable<WorkOrder> WithNames(IQueryable<WorkOrder> query) => query
            .Include(w => w.Category)
            .Include(w => w.Location)
            .Include(w => w.Requester)
            .Include(w => w.AssignedStaff);

        public async Task<(List<WorkOrder> Items, int Total)> SearchAsync(
            CurrentUser user, WorkOrderFilter filter, int pageSize)
        {
            var query = VisibleTo(user).AsNoTracking();

            if (!string.IsNullOrWhiteSpace(filter.Search))
            {
                var term = filter.Search.Trim();
                query = query.Where(w => w.Number.Contains(term) || w.Title.Contains(term) || w.RoomArea.Contains(term));
            }
            if (filter.Status.HasValue)
            {
                var status = filter.Status.Value;
                query = query.Where(w => w.Status == status);
            }
            if (filter.CategoryId.HasValue)
            {
                var categoryId = filter.CategoryId.Value;
                query = query.Where(w => w.CategoryId == categoryId);
            }
            if (filter.Priority.HasValue)
            {
                var priority = filter.Priority.Value;
                query = query.Where(w => w.Priority == priority);
            }
            if (filter.Overdue)
            {
                var today = AppClock.Today;
                query = query.Where(w => w.TargetDate != null && w.TargetDate < today
                    && w.Status != WorkOrderStatus.Completed && w.Status != WorkOrderStatus.Cancelled);
            }
            if (filter.Mine && user.Role == UserRole.Staff)
            {
                query = query.Where(w => w.AssignedStaffId == user.Id);
            }

            var total = await query.CountAsync();
            var itemsQuery = WithNames(query);
            if (user.Role == UserRole.Requester)
            {
                itemsQuery = itemsQuery.Include(w => w.Feedback);
            }
            var items = await itemsQuery
                .OrderByDescending(w => w.RequestedAt)
                .ThenByDescending(w => w.Id)
                .Skip((filter.Page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();
            return (items, total);
        }

        public async Task<Dictionary<WorkOrderStatus, int>> GetStatusCountsAsync(CurrentUser user)
        {
            var statusCounts = await VisibleTo(user).AsNoTracking()
                .GroupBy(w => w.Status)
                .Select(group => new { Status = group.Key, Count = group.Count() })
                .ToListAsync();

            return Enum.GetValues<WorkOrderStatus>().ToDictionary(
                status => status,
                status => statusCounts.FirstOrDefault(item => item.Status == status)?.Count ?? 0);
        }

        public async Task<StaffTaskSummary> GetStaffTaskSummaryAsync(CurrentUser user)
        {
            var today = AppClock.Today;
            var summary = await _context.WorkOrders.AsNoTracking()
                .Where(w => w.AssignedStaffId == user.Id)
                .GroupBy(w => w.AssignedStaffId)
                .Select(group => new StaffTaskSummary(
                    group.Count(w => w.Status == WorkOrderStatus.Accepted),
                    group.Count(w => w.Status == WorkOrderStatus.Ongoing),
                    group.Count(w => w.Status == WorkOrderStatus.Completed),
                    group.Count(w => (w.Status == WorkOrderStatus.Accepted || w.Status == WorkOrderStatus.Ongoing)
                        && w.TargetDate != null && w.TargetDate < today),
                    group.Where(w => w.Status == WorkOrderStatus.Completed)
                        .Sum(w => w.HoursSpent ?? 0m)))
                .SingleOrDefaultAsync();

            return summary ?? new StaffTaskSummary(0, 0, 0, 0, 0m);
        }

        public async Task<WorkOrder?> GetAsync(int id, CurrentUser user)
        {
            return await WithNames(VisibleTo(user))
                .Include(w => w.History)
                .Include(w => w.Feedback)
                .FirstOrDefaultAsync(w => w.Id == id);
        }

        // Possible duplicate: an unfinished request for the same room with the same category or title.
        public async Task<List<WorkOrder>> FindDuplicatesAsync(WorkOrderFormViewModel model)
        {
            var sameLocation = await _context.WorkOrders.AsNoTracking()
                .Where(w => w.LocationId == model.LocationId
                    && w.Status != WorkOrderStatus.Completed && w.Status != WorkOrderStatus.Cancelled)
                .OrderByDescending(w => w.RequestedAt)
                .ToListAsync();

            static string Clean(string? text) =>
                new string((text ?? string.Empty).Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant();

            var room = Clean(model.RoomArea);
            var title = Clean(model.Title);
            return sameLocation
                .Where(w => Clean(w.RoomArea) == room && (w.CategoryId == model.CategoryId || Clean(w.Title) == title))
                .Take(5)
                .ToList();
        }

        public async Task<WorkOrder> CreateAsync(WorkOrderFormViewModel model, CurrentUser user)
        {
            var order = new WorkOrder
            {
                // Temporary unique value; replaced once the database has assigned an Id.
                Number = Guid.NewGuid().ToString("N")[..20],
                RequesterId = user.Id,
                RequestedAt = AppClock.Now
            };
            Apply(order, model);
            AddHistory(order, "Request submitted.", user);

            await using var transaction = await _context.Database.BeginTransactionAsync();
            _context.WorkOrders.Add(order);
            await _context.SaveChangesAsync();

            order.Number = $"WO-{order.RequestedAt.Year}-{order.Id:D5}";
            await NotifyStaffAsync(order, $"New {order.Priority} request {order.Number}: {order.Title}");
            _audit.Add("Create request", $"{order.Number}: {order.Title}", user.Id, user.Name);
            await _context.SaveChangesAsync();
            await transaction.CommitAsync();
            return order;
        }

        public Task<string?> UpdateAsync(int id, WorkOrderFormViewModel model, CurrentUser user) =>
            ChangeAsync(id, user, order =>
            {
                if (order.RequesterId != user.Id) return Fail("Only the requester can edit this request.");
                if (order.Status != WorkOrderStatus.Pending) return Fail("Only pending requests can be edited.");
                // The form carries the version it was opened with.
                if (order.Version != model.Version) return Fail(ChangedMessage);

                Apply(order, model);
                AddHistory(order, "Request details edited.", user);
                _audit.Add("Edit request", order.Number, user.Id, user.Name);
                return Ok();
            });

        public Task<string?> CancelAsync(int id, CurrentUser user) =>
            ChangeAsync(id, user, async order =>
            {
                if (order.RequesterId != user.Id) return "Only the requester can cancel this request.";
                if (order.Status != WorkOrderStatus.Pending) return "Only pending requests can be cancelled.";

                order.Status = WorkOrderStatus.Cancelled;
                order.CancelledAt = AppClock.Now;
                AddHistory(order, "Request cancelled by requester.", user);
                await NotifyStaffAsync(order, $"Request {order.Number} was cancelled: {order.Title}");
                _audit.Add("Cancel request", order.Number, user.Id, user.Name);
                return null;
            });

        public Task<string?> AcceptAsync(int id, DateTime targetDate, string? remarks, CurrentUser user) =>
            ChangeAsync(id, user, order =>
            {
                if (user.Role != UserRole.Staff) return Fail("Only maintenance staff can accept requests.");
                if (order.Status != WorkOrderStatus.Pending) return Fail("This request is no longer pending.");
                if (targetDate.Date < AppClock.Today) return Fail("The target completion date cannot be in the past.");

                order.Status = WorkOrderStatus.Accepted;
                order.AssignedStaffId = user.Id;
                order.AcceptedAt = AppClock.Now;
                order.TargetDate = targetDate.Date;
                var note = $"Accepted. Target completion: {targetDate:MMM d, yyyy}.";
                if (!string.IsNullOrWhiteSpace(remarks)) note += $" Remarks: {remarks.Trim()}";
                AddHistory(order, note, user);
                NotifyRequester(order, $"{order.Number} was accepted by {user.Name}. Target date: {targetDate:MMM d, yyyy}.");
                _audit.Add("Accept work order", $"{order.Number}, target {targetDate:yyyy-MM-dd}", user.Id, user.Name);
                return Ok();
            });

        public Task<string?> StartAsync(int id, CurrentUser user) =>
            ChangeAsync(id, user, order =>
            {
                if (order.AssignedStaffId != user.Id) return Fail("Only the assigned staff member can start this job.");
                if (order.Status != WorkOrderStatus.Accepted) return Fail("Only accepted work orders can be started.");

                order.Status = WorkOrderStatus.Ongoing;
                order.StartedAt = AppClock.Now;
                AddHistory(order, "Work started.", user);
                NotifyRequester(order, $"Work on {order.Number} has started.");
                _audit.Add("Start work order", order.Number, user.Id, user.Name);
                return Ok();
            });

        public Task<string?> AddProgressAsync(int id, string note, CurrentUser user) =>
            ChangeAsync(id, user, order =>
            {
                if (order.AssignedStaffId != user.Id) return Fail("Only the assigned staff member can post progress.");
                if (order.Status != WorkOrderStatus.Ongoing) return Fail("Start the job before posting progress notes.");

                AddHistory(order, note.Trim(), user);
                _audit.Add("Post progress", order.Number, user.Id, user.Name);
                return Ok();
            });

        public Task<string?> CompleteAsync(int id, string remarks, decimal hours, CurrentUser user) =>
            ChangeAsync(id, user, order =>
            {
                if (order.AssignedStaffId != user.Id) return Fail("Only the assigned staff member can complete this job.");
                if (order.Status != WorkOrderStatus.Ongoing) return Fail("Only ongoing work orders can be completed.");

                order.Status = WorkOrderStatus.Completed;
                order.CompletedAt = AppClock.Now;
                order.CompletionRemarks = remarks.Trim();
                order.HoursSpent = hours;
                AddHistory(order, $"Completed in {hours:0.##} hour(s). {remarks.Trim()}", user);
                NotifyRequester(order, $"{order.Number} is completed. Please rate the work.");
                _audit.Add("Complete work order", $"{order.Number}, {hours:0.##} hour(s)", user.Id, user.Name);
                return Ok();
            });

        public Task<string?> RateAsync(int id, int rating, string? comment, CurrentUser user) =>
            ChangeAsync(id, user, order =>
            {
                if (order.RequesterId != user.Id) return Fail("Only the requester can rate this work order.");
                if (order.Status != WorkOrderStatus.Completed) return Fail("Only completed work orders can be rated.");
                if (order.Feedback != null) return Fail("You already rated this work order.");

                _context.Feedbacks.Add(new Feedback
                {
                    WorkOrderId = order.Id,
                    Rating = rating,
                    Comment = comment?.Trim(),
                    CreatedAt = AppClock.Now
                });
                _audit.Add("Rate work order", $"{order.Number}: {rating}/5", user.Id, user.Name);
                return Ok();
            });

        public async Task<List<StaffWorkload>> GetWorkloadAsync()
        {
            var staff = await _context.Users.AsNoTracking()
                .Where(u => u.Role == UserRole.Staff && u.IsActive)
                .OrderBy(u => u.FullName)
                .ToListAsync();
            var open = await _context.WorkOrders.AsNoTracking()
                .Where(w => w.AssignedStaffId != null
                    && (w.Status == WorkOrderStatus.Accepted || w.Status == WorkOrderStatus.Ongoing))
                .ToListAsync();

            return staff.Select(s =>
            {
                var mine = open.Where(w => w.AssignedStaffId == s.Id).ToList();
                return new StaffWorkload(
                    s.FullName,
                    mine.Count(w => w.Status == WorkOrderStatus.Accepted),
                    mine.Count(w => w.Status == WorkOrderStatus.Ongoing),
                    mine.Count(w => w.IsOverdue));
            }).ToList();
        }

        public async Task<DashboardViewModel> GetDashboardAsync(CurrentUser user)
        {
            var dashboardOrders = WithNames(VisibleTo(user).AsNoTracking());
            if (user.Role == UserRole.Requester)
            {
                dashboardOrders = dashboardOrders.Include(w => w.Feedback);
            }
            var orders = await dashboardOrders.ToListAsync();
            var model = new DashboardViewModel
            {
                Role = user.Role,
                StatusCounts = Enum.GetValues<WorkOrderStatus>()
                    .ToDictionary(s => s, s => orders.Count(w => w.Status == s)),
                Overdue = orders.Where(w => w.IsOverdue).OrderBy(w => w.TargetDate).ToList()
            };

            if (user.Role == UserRole.Staff)
            {
                model.Incoming = orders.Where(w => w.Status == WorkOrderStatus.Pending)
                    .OrderByDescending(w => w.Priority).ThenBy(w => w.RequestedAt).ToList();
                model.MyTasks = orders.Where(w => w.AssignedStaffId == user.Id && w.IsOpen)
                    .OrderBy(w => w.TargetDate).ToList();
            }
            else
            {
                model.Recent = orders.OrderByDescending(w => w.RequestedAt)
                    .Take(user.Role == UserRole.Requester ? 5 : 8).ToList();
            }

            if (user.Role != UserRole.Requester)
            {
                model.Workload = await GetWorkloadAsync();
            }
            if (user.Role == UserRole.Admin)
            {
                var ratingCounts = await _context.Feedbacks.AsNoTracking()
                    .GroupBy(f => f.Rating)
                    .Select(group => new { Rating = group.Key, Count = group.Count() })
                    .ToListAsync();
                model.RatingCount = ratingCounts.Sum(item => item.Count);
                model.RatingBreakdown = Enumerable.Range(1, 5).ToDictionary(
                    rating => rating,
                    rating => ratingCounts.FirstOrDefault(item => item.Rating == rating)?.Count ?? 0);
                model.AverageRating = model.RatingCount > 0
                    ? ratingCounts.Sum(item => item.Rating * item.Count) / (double)model.RatingCount
                    : null;
            }
            return model;
        }

        // ----- helpers -----

        private static Task<string?> Ok() => Task.FromResult<string?>(null);
        private static Task<string?> Fail(string message) => Task.FromResult<string?>(message);

        // Loads the order, applies the change, and saves it together with its history and logs.
        private async Task<string?> ChangeAsync(int id, CurrentUser user, Func<WorkOrder, Task<string?>> change)
        {
            var order = await GetAsync(id, user);
            if (order == null) return NotFoundMessage;

            var error = await change(order);
            if (error != null) return error;

            order.Version++;
            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                return ChangedMessage;
            }
            return null;
        }

        private static void Apply(WorkOrder order, WorkOrderFormViewModel model)
        {
            order.Title = model.Title.Trim();
            order.Description = model.Description.Trim();
            order.CategoryId = model.CategoryId!.Value;
            order.LocationId = model.LocationId!.Value;
            order.RoomArea = model.RoomArea.Trim();
            order.Priority = model.Priority!.Value;
        }

        private static void AddHistory(WorkOrder order, string note, CurrentUser user)
        {
            order.History.Add(new WorkOrderHistory
            {
                Status = order.Status,
                Note = note.Length > 1000 ? note[..1000] : note,
                UserName = user.Name,
                CreatedAt = AppClock.Now
            });
        }

        private void NotifyRequester(WorkOrder order, string message) => Notify(order.RequesterId, order, message);

        private async Task NotifyStaffAsync(WorkOrder order, string message)
        {
            var staffIds = await _context.Users
                .Where(u => u.Role == UserRole.Staff && u.IsActive)
                .Select(u => u.Id)
                .ToListAsync();
            foreach (var staffId in staffIds)
            {
                Notify(staffId, order, message);
            }
        }

        private void Notify(int userId, WorkOrder order, string message)
        {
            _context.Notifications.Add(new Notification
            {
                UserId = userId,
                WorkOrderId = order.Id,
                Message = message.Length > 300 ? message[..300] : message,
                CreatedAt = AppClock.Now
            });
        }
    }
}
