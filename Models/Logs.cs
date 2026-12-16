using System.ComponentModel.DataAnnotations;

namespace DwccWorkOrderSystem.Models
{
    public class Notification
    {
        public int Id { get; set; }
        public int UserId { get; set; }
        public AppUser? User { get; set; }
        public int? WorkOrderId { get; set; }
        public WorkOrder? WorkOrder { get; set; }
        [Required, StringLength(300)]
        public string Message { get; set; } = string.Empty;
        public bool IsRead { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public class AuditLog
    {
        public int Id { get; set; }
        public int? UserId { get; set; }
        [Required, StringLength(100)]
        public string UserName { get; set; } = string.Empty;
        [Required, StringLength(60)]
        public string Action { get; set; } = string.Empty;
        [Required, StringLength(500)]
        public string Details { get; set; } = string.Empty;
        [StringLength(45)]
        public string? IpAddress { get; set; }
        public DateTime CreatedAt { get; set; }
    }
}
