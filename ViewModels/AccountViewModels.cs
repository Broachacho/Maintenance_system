using System.ComponentModel.DataAnnotations;
using DwccWorkOrderSystem.Models;

namespace DwccWorkOrderSystem.ViewModels
{
    public class LoginViewModel
    {
        [Required(ErrorMessage = "Please enter your username."), StringLength(50)]
        public string Username { get; set; } = string.Empty;

        [Required(ErrorMessage = "Please enter your password."), DataType(DataType.Password), StringLength(100)]
        public string Password { get; set; } = string.Empty;
    }

    public class ChangePasswordViewModel
    {
        public AccountProfileViewModel Profile { get; set; } = new();
        public bool IsRequired { get; set; }

        [DataType(DataType.Password), Display(Name = "Current Password")]
        public string? CurrentPassword { get; set; }

        [Required, DataType(DataType.Password), Display(Name = "New Password")]
        [StringLength(100, MinimumLength = 8, ErrorMessage = "Use at least 8 characters.")]
        [RegularExpression(@"^(?=.*[A-Z])(?=.*\d).+$",
            ErrorMessage = "Use at least one uppercase letter and one number.")]
        public string NewPassword { get; set; } = string.Empty;

        [Required, DataType(DataType.Password), Display(Name = "Confirm New Password")]
        [Compare(nameof(NewPassword), ErrorMessage = "The passwords do not match.")]
        public string ConfirmPassword { get; set; } = string.Empty;
    }

    public class AccountProfileViewModel
    {
        public string Username { get; set; } = string.Empty;
        public string FullName { get; set; } = string.Empty;
        public UserRole Role { get; set; }

        public string RoleAccess => Role switch
        {
            UserRole.Admin => "Can manage users, locations, categories, and work orders.",
            UserRole.Staff => "Can claim, track, and complete assigned maintenance work orders.",
            _ => "Can submit, track, and rate maintenance work orders."
        };
    }

    public class UserFormViewModel
    {
        public int Id { get; set; }
        public bool CanRetainAdminRole { get; set; }

        [Required, StringLength(50)]
        [RegularExpression(@"^[A-Za-z0-9._-]+$", ErrorMessage = "Use letters, numbers, dot, dash or underscore.")]
        public string Username { get; set; } = string.Empty;

        [Required, StringLength(100), Display(Name = "Full Name")]
        public string FullName { get; set; } = string.Empty;

        [Required]
        public UserRole? Role { get; set; }

        [Display(Name = "Account is active")]
        public bool IsActive { get; set; } = true;

        [Display(Name = "Require password change on first login")]
        public bool RequirePasswordChange { get; set; } = true;

        // Required for new accounts; leave blank when editing to keep the current password.
        [DataType(DataType.Password)]
        [StringLength(100, MinimumLength = 8, ErrorMessage = "Use at least 8 characters.")]
        public string? Password { get; set; }
    }

    public class ResetUserPasswordViewModel
    {
        public int UserId { get; set; }
        public string FullName { get; set; } = string.Empty;

        [Required, DataType(DataType.Password), Display(Name = "Temporary password")]
        [StringLength(100, MinimumLength = 8, ErrorMessage = "Use at least 8 characters.")]
        public string TemporaryPassword { get; set; } = string.Empty;

        [Required, DataType(DataType.Password), Display(Name = "Confirm temporary password")]
        [Compare(nameof(TemporaryPassword), ErrorMessage = "The passwords do not match.")]
        public string ConfirmTemporaryPassword { get; set; } = string.Empty;
    }
}
