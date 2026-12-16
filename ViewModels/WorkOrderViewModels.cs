using System.ComponentModel.DataAnnotations;
using DwccWorkOrderSystem.Models;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace DwccWorkOrderSystem.ViewModels
{
    public class WorkOrderFormViewModel
    {
        public int Id { get; set; }
        public int Version { get; set; }
        public string? WorkOrderNumber { get; set; }

        [Required(ErrorMessage = "Title is required."), StringLength(100)]
        public string Title { get; set; } = string.Empty;

        [Required(ErrorMessage = "Please describe the problem."), StringLength(1000)]
        [Display(Name = "Problem Description")]
        public string Description { get; set; } = string.Empty;

        [Required(ErrorMessage = "Please choose a category."), Display(Name = "Category")]
        public int? CategoryId { get; set; }

        [Required(ErrorMessage = "Please choose a location."), Display(Name = "DWCC Location")]
        public int? LocationId { get; set; }

        [Required(ErrorMessage = "Room or area is required."), StringLength(100)]
        [Display(Name = "Room or Area")]
        public string RoomArea { get; set; } = string.Empty;

        [Required(ErrorMessage = "Please choose a priority.")]
        public Priority? Priority { get; set; }

        [Display(Name = "Submit anyway: my request is different")]
        public bool ConfirmDuplicate { get; set; }

        // Filled by the controller for the page; not posted back.
        public List<SelectListItem> Categories { get; set; } = new();
        public List<SelectListItem> Locations { get; set; } = new();
        public List<WorkOrder> Duplicates { get; set; } = new();
    }

    public class WorkOrderFilter
    {
        public string? Search { get; set; }
        public WorkOrderStatus? Status { get; set; }
        public int? CategoryId { get; set; }
        public Priority? Priority { get; set; }
        public bool Overdue { get; set; }
        public bool Mine { get; set; }
        public int Page { get; set; } = 1;
    }

    public class WorkOrderListViewModel
    {
        public List<WorkOrder> Items { get; set; } = new();
        public List<Category> Categories { get; set; } = new();
        public WorkOrderFilter Filter { get; set; } = new();
        public Dictionary<WorkOrderStatus, int> StatusCounts { get; set; } = new();
        public StaffTaskSummary? StaffTaskSummary { get; set; }
        public int AllCount { get; set; }
        public int Total { get; set; }
        public int TotalPages { get; set; }
    }

    public class FeedbackRatingsViewModel
    {
        public double? AverageRating { get; set; }
        public int FeedbackCount { get; set; }
        public int PendingFeedbackCount { get; set; }
        public List<PendingFeedbackItem> PendingFeedback { get; set; } = new();
        public List<FeedbackHistoryItem> FeedbackHistory { get; set; } = new();
        public string? Search { get; set; }
        public int? RatingFilter { get; set; }
        public string SortOrder { get; set; } = "newest";
        public int Page { get; set; } = 1;
        public int TotalPages { get; set; }
        public int TotalHistoryCount { get; set; }
    }

    public record PendingFeedbackItem(
        int WorkOrderId, string Number, string Title, string Location, string RoomArea,
        string StaffName, DateTime? CompletedAt);

    public record FeedbackHistoryItem(
        int WorkOrderId, string Number, string Title, DateTime? CompletedAt,
        string StaffName, int Rating, string? Comment);

    public record StaffTaskSummary(int Accepted, int Ongoing, int Completed, int Overdue, decimal HoursLogged);

    public record StaffWorkload(string Name, int Accepted, int Ongoing, int Overdue)
    {
        public int Open => Accepted + Ongoing;
    }

    public class DashboardViewModel
    {
        public UserRole Role { get; set; }
        public Dictionary<WorkOrderStatus, int> StatusCounts { get; set; } = new();
        public List<WorkOrder> Overdue { get; set; } = new();
        public List<WorkOrder> Incoming { get; set; } = new();
        public List<WorkOrder> MyTasks { get; set; } = new();
        public List<WorkOrder> Recent { get; set; } = new();
        public WorkOrderListViewModel RequestList { get; set; } = new();
        public List<StaffWorkload> Workload { get; set; } = new();
        public double? AverageRating { get; set; }
        public int RatingCount { get; set; }
        public Dictionary<int, int> RatingBreakdown { get; set; } = new();
    }
}
