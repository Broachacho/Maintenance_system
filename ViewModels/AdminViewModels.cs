using DwccWorkOrderSystem.Models;

namespace DwccWorkOrderSystem.ViewModels
{
    public record LookupRow(int Id, string Name, bool IsActive, DateTime? UpdatedAt = null, string? Type = null);

    public class LookupPageViewModel
    {
        public string Title { get; set; } = string.Empty;
        public string SaveAction { get; set; } = string.Empty;
        public List<LookupRow> Rows { get; set; } = new();
    }

    public record AuditUserOption(int Id, string Name, UserRole Role);

    public class AuditLogViewModel
    {
        public List<AuditLog> Items { get; set; } = new();
        public List<AuditUserOption> Users { get; set; } = new();
        public List<string> Actions { get; set; } = new();
        public string? Search { get; set; }
        public int? UserId { get; set; }
        public string? ActionName { get; set; }
        public DateTime? FromDate { get; set; }
        public DateTime? ToDate { get; set; }
        public string? DateError { get; set; }
        public int Page { get; set; }
        public int TotalPages { get; set; }
        public int TotalCount { get; set; }
    }

    public class UserListViewModel
    {
        public List<AppUser> Items { get; set; } = new();
        public string? Search { get; set; }
        public UserRole? Role { get; set; }
        public string? Status { get; set; }
        public int Page { get; set; }
        public int TotalPages { get; set; }
        public int TotalCount { get; set; }
        public int ActiveCount { get; set; }
        public int LockedCount { get; set; }
    }
}
