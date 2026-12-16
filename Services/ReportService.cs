using System.Text;
using DwccWorkOrderSystem.Data;
using DwccWorkOrderSystem.Models;
using DwccWorkOrderSystem.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace DwccWorkOrderSystem.Services
{
    public class ReportService : IReportService
    {
        private readonly AppDbContext _context;

        public ReportService(AppDbContext context)
        {
            _context = context;
        }

        public async Task<ReportTable> BuildAsync(
            ReportType type, DateTime from, DateTime to, int? categoryId = null, int? locationId = null)
        {
            var start = from.Date;
            var end = to.Date.AddDays(1); // include the whole "to" day
            bool InRange(DateTime? date) => date.HasValue && date.Value >= start && date.Value < end;

            var all = await _context.WorkOrders.AsNoTracking()
                .Include(w => w.Category)
                .Include(w => w.Location)
                .Include(w => w.Requester)
                .Include(w => w.AssignedStaff)
                .Include(w => w.Feedback)
                .OrderBy(w => w.RequestedAt)
                .ToListAsync();
            if (categoryId.HasValue)
            {
                all = all.Where(w => w.CategoryId == categoryId.Value).ToList();
            }
            if (locationId.HasValue)
            {
                all = all.Where(w => w.LocationId == locationId.Value).ToList();
            }

            static string Day(DateTime? d) => d?.ToString("yyyy-MM-dd") ?? "";
            static string Staff(WorkOrder w) => w.AssignedStaff?.FullName ?? "";

            ReportTable Table(string basis, string[] columns, IEnumerable<string[]> rows) => new()
            {
                Title = type.Label(),
                Basis = basis,
                Columns = columns,
                Rows = rows.ToList()
            };

            switch (type)
            {
                case ReportType.Completed:
                    var completed = all
                        .Where(w => w.Status == WorkOrderStatus.Completed && InRange(w.CompletedAt))
                        .ToList();
                    var completionDurations = completed
                        .Where(w => w.CompletedAt.HasValue)
                        .Select(w => (w.CompletedAt!.Value - w.RequestedAt).TotalDays)
                        .ToList();
                    var completedTable = Table("Filtered by completion date.",
                        new[] { "WO Number", "Title", "Location", "Room / Area", "Assigned Staff", "Completed Date", "Hours Spent", "Completion Remarks" },
                        completed.Select(w => new[] { w.Number, w.Title, w.Location?.Name ?? "", w.RoomArea, Staff(w),
                            Day(w.CompletedAt), $"{(w.HoursSpent ?? 0m):0.00} hrs", w.CompletionRemarks ?? "" }));
                    completedTable.Summary = new ReportSummaryViewModel
                    {
                        TotalCompleted = completed.Count,
                        TotalHours = completed.Sum(w => w.HoursSpent ?? 0m),
                        AverageCompletionDays = completionDurations.Count == 0 ? null : completionDurations.Average(),
                        StaffUtilized = completed.Where(w => w.AssignedStaffId.HasValue)
                            .Select(w => w.AssignedStaffId).Distinct().Count()
                    };
                    return completedTable;

                case ReportType.Pending:
                    return Table("Still pending; filtered by request date.",
                        new[] { "WO Number", "Title", "Location", "Room/Area", "Priority", "Requester", "Requested" },
                        all.Where(w => w.Status == WorkOrderStatus.Pending && InRange(w.RequestedAt))
                           .Select(w => new[] { w.Number, w.Title, w.Location!.Name, w.RoomArea,
                               w.Priority.ToString(), w.Requester!.FullName, Day(w.RequestedAt) }));

                case ReportType.Overdue:
                    return Table("Unfinished and past the target date; filtered by target date.",
                        new[] { "WO Number", "Title", "Location", "Staff", "Status", "Target Date", "Days Late" },
                        all.Where(w => w.IsOverdue && InRange(w.TargetDate))
                           .Select(w => new[] { w.Number, w.Title, w.Location!.Name, Staff(w), w.Status.ToString(),
                               Day(w.TargetDate), (AppClock.Today - w.TargetDate!.Value.Date).Days.ToString() }));

                case ReportType.Cancelled:
                    return Table("Filtered by cancellation date.",
                        new[] { "WO Number", "Title", "Location", "Requester", "Requested", "Cancelled" },
                        all.Where(w => w.Status == WorkOrderStatus.Cancelled && InRange(w.CancelledAt))
                           .Select(w => new[] { w.Number, w.Title, w.Location!.Name, w.Requester!.FullName,
                               Day(w.RequestedAt), Day(w.CancelledAt) }));

                case ReportType.AcceptedByStaff:
                    return Table("Work orders accepted in the date range, with their current status.",
                        new[] { "Staff", "Accepted", "Still Open", "Completed", "Overdue", "Hours" },
                        all.Where(w => InRange(w.AcceptedAt))
                           .GroupBy(w => Staff(w))
                           .OrderBy(g => g.Key)
                           .Select(g => new[] { g.Key, g.Count().ToString(), g.Count(w => w.IsOpen).ToString(),
                               g.Count(w => w.Status == WorkOrderStatus.Completed).ToString(),
                               g.Count(w => w.IsOverdue).ToString(), $"{g.Sum(w => w.HoursSpent ?? 0):0.##}" }));

                case ReportType.Feedback:
                    return Table("Filtered by the date the feedback was given.",
                        new[] { "WO Number", "Title", "Staff", "Requester", "Rating", "Comment", "Date" },
                        all.Where(w => w.Feedback != null && InRange(w.Feedback.CreatedAt))
                           .Select(w => new[] { w.Number, w.Title, Staff(w), w.Requester!.FullName,
                               w.Feedback!.Rating.ToString(), w.Feedback.Comment ?? "", Day(w.Feedback.CreatedAt) }));

                default: // Categories and Locations
                    var byCategory = type == ReportType.Categories;
                    return Table("Requests made in the date range.",
                        new[] { byCategory ? "Category" : "Location", "Total", "Pending", "Accepted",
                                "Ongoing", "Completed", "Cancelled", "Overdue" },
                        all.Where(w => InRange(w.RequestedAt))
                           .GroupBy(w => byCategory ? w.Category!.Name : w.Location!.Name)
                           .OrderByDescending(g => g.Count()).ThenBy(g => g.Key)
                           .Select(g => new[] { g.Key, g.Count().ToString(),
                               g.Count(w => w.Status == WorkOrderStatus.Pending).ToString(),
                               g.Count(w => w.Status == WorkOrderStatus.Accepted).ToString(),
                               g.Count(w => w.Status == WorkOrderStatus.Ongoing).ToString(),
                               g.Count(w => w.Status == WorkOrderStatus.Completed).ToString(),
                               g.Count(w => w.Status == WorkOrderStatus.Cancelled).ToString(),
                               g.Count(w => w.IsOverdue).ToString() }));
            }
        }

        public string ToCsv(ReportTable table)
        {
            static string Cell(string value)
            {
                // Stops spreadsheet programs from running user text as a formula.
                if (value.Length > 0 && "=+-@\t\r".Contains(value[0])) value = "'" + value;
                return "\"" + value.Replace("\"", "\"\"") + "\"";
            }

            var csv = new StringBuilder();
            csv.AppendLine(string.Join(",", table.Columns.Select(Cell)));
            foreach (var row in table.Rows)
            {
                csv.AppendLine(string.Join(",", row.Select(Cell)));
            }
            return csv.ToString();
        }
    }
}
