using System.ComponentModel.DataAnnotations;

namespace DwccWorkOrderSystem.Models
{
    public class WorkOrder
    {
        public int Id { get; set; }
        [Required, StringLength(20)]
        public string Number { get; set; } = string.Empty;
        [Required, StringLength(100)]
        public string Title { get; set; } = string.Empty;
        [Required, StringLength(1000)]
        public string Description { get; set; } = string.Empty;
        public int CategoryId { get; set; }
        public Category? Category { get; set; }
        public int LocationId { get; set; }
        public Location? Location { get; set; }
        [Required, StringLength(100)]
        public string RoomArea { get; set; } = string.Empty;
        public Priority Priority { get; set; }
        public WorkOrderStatus Status { get; set; } = WorkOrderStatus.Pending;
        public DateTime RequestedAt { get; set; }
        public int RequesterId { get; set; }
        public AppUser? Requester { get; set; }
        public int? AssignedStaffId { get; set; }
        public AppUser? AssignedStaff { get; set; }
        public DateTime? AcceptedAt { get; set; }
        public DateTime? TargetDate { get; set; }
        public DateTime? StartedAt { get; set; }
        public DateTime? CompletedAt { get; set; }
        public DateTime? CancelledAt { get; set; }
        [StringLength(1000)]
        public string? CompletionRemarks { get; set; }
        public decimal? HoursSpent { get; set; }
        // Concurrency token: stops two people from changing the same work order at once.
        public int Version { get; set; }

        public List<WorkOrderHistory> History { get; set; } = new();
        public Feedback? Feedback { get; set; }

        public bool IsOpen => Status is WorkOrderStatus.Pending
            or WorkOrderStatus.Accepted or WorkOrderStatus.Ongoing;

        public bool IsOverdue => IsOpen && TargetDate.HasValue && TargetDate.Value.Date < AppClock.Today;
    }

    public class WorkOrderHistory
    {
        public int Id { get; set; }
        public int WorkOrderId { get; set; }
        public WorkOrder? WorkOrder { get; set; }
        public WorkOrderStatus Status { get; set; }
        [Required, StringLength(1000)]
        public string Note { get; set; } = string.Empty;
        [Required, StringLength(100)]
        public string UserName { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
    }

    public class Feedback
    {
        public int Id { get; set; }
        public int WorkOrderId { get; set; }
        public WorkOrder? WorkOrder { get; set; }
        [Range(1, 5)]
        public int Rating { get; set; }
        [StringLength(500)]
        public string? Comment { get; set; }
        public DateTime CreatedAt { get; set; }
    }
}
