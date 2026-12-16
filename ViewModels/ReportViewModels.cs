using DwccWorkOrderSystem.Models;

namespace DwccWorkOrderSystem.ViewModels
{
    public enum ReportType
    {
        Completed, Pending, Overdue, Cancelled, AcceptedByStaff, Feedback, Categories, Locations
    }

    public static class ReportTypeExtensions
    {
        public static string Label(this ReportType type) => type switch
        {
            ReportType.Completed => "Completed Work Orders",
            ReportType.Pending => "Pending Work Orders",
            ReportType.Overdue => "Overdue Work Orders",
            ReportType.Cancelled => "Cancelled Work Orders",
            ReportType.AcceptedByStaff => "Accepted Work Orders per Staff",
            ReportType.Feedback => "Requester Feedback",
            ReportType.Categories => "Work Orders by Category",
            _ => "Work Orders by Location"
        };
    }

    public class ReportTable
    {
        public string Title { get; set; } = string.Empty;
        public string Basis { get; set; } = string.Empty;
        public string[] Columns { get; set; } = Array.Empty<string>();
        public List<string[]> Rows { get; set; } = new();
        public ReportSummaryViewModel? Summary { get; set; }
    }

    public class ReportSummaryViewModel
    {
        public int TotalCompleted { get; set; }
        public decimal TotalHours { get; set; }
        public double? AverageCompletionDays { get; set; }
        public int StaffUtilized { get; set; }
    }

    public class ReportViewModel
    {
        public ReportType Type { get; set; }
        public DateTime From { get; set; }
        public DateTime To { get; set; }
        public int? CategoryId { get; set; }
        public int? LocationId { get; set; }
        public List<Category> Categories { get; set; } = new();
        public List<Location> Locations { get; set; } = new();
        public DateTime GeneratedAt { get; set; }
        public ReportTable Table { get; set; } = new();
    }
}
