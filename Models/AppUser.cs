using System.ComponentModel.DataAnnotations;

namespace DwccWorkOrderSystem.Models
{
    public class AppUser
    {
        public int Id { get; set; }
        [Required, StringLength(50)]
        public string Username { get; set; } = string.Empty;
        [Required, StringLength(100)]
        public string FullName { get; set; } = string.Empty;
        [Required, StringLength(200)]
        public string PasswordHash { get; set; } = string.Empty;
        public UserRole Role { get; set; }
        public bool IsActive { get; set; } = true;
        public bool MustChangePassword { get; set; }
        public int FailedLoginCount { get; set; }
        public DateTime? LockoutEnd { get; set; }
        // Changes to revoke existing sessions after a security-sensitive account update.
        [Required, StringLength(40)]
        public string SecurityStamp { get; set; } = Guid.NewGuid().ToString("N");
        public DateTime CreatedAt { get; set; }
        public DateTime? LastLoginAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
    }
}
