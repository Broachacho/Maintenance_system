using System.Security.Claims;
using DwccWorkOrderSystem.Data;
using DwccWorkOrderSystem.Models;
using DwccWorkOrderSystem.Services;
using DwccWorkOrderSystem.ViewModels;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DwccWorkOrderSystem.Controllers
{
    public class AccountController : Controller
    {
        private const int MaxFailedLogins = 5;
        private static readonly TimeSpan LockoutTime = TimeSpan.FromMinutes(5);

        private readonly AppDbContext _context;
        private readonly IPasswordHasher<AppUser> _hasher;
        private readonly IAuditService _audit;

        public AccountController(AppDbContext context, IPasswordHasher<AppUser> hasher, IAuditService audit)
        {
            _context = context;
            _hasher = hasher;
            _audit = audit;
        }

        [AllowAnonymous, HttpGet]
        public IActionResult Login()
        {
            return User.Identity?.IsAuthenticated == true
                ? RedirectToAction("Index", "Home")
                : View(new LoginViewModel());
        }

        [AllowAnonymous, HttpPost]
        public async Task<IActionResult> Login(LoginViewModel model, string? returnUrl)
        {
            if (!ModelState.IsValid) return View(model);

            var username = model.Username.Trim();
            var user = await _context.Users.FirstOrDefaultAsync(u => u.Username == username);

            if (user == null || !user.IsActive)
            {
                await _audit.WriteAsync("Login failed", $"Unknown or inactive username: {username}", null, username);
                ModelState.AddModelError(nameof(model.Password), "Invalid username or password.");
                return View(model);
            }

            if (user.LockoutEnd > AppClock.Now)
            {
                return Locked(model, user);
            }

            var result = _hasher.VerifyHashedPassword(user, user.PasswordHash, model.Password);
            if (result == PasswordVerificationResult.Failed)
            {
                user.FailedLoginCount++;
                if (user.FailedLoginCount >= MaxFailedLogins)
                {
                    user.FailedLoginCount = 0;
                    user.LockoutEnd = AppClock.Now.Add(LockoutTime);
                    await _audit.WriteAsync("Account locked", "Five wrong passwords.", user.Id, user.FullName);
                    return Locked(model, user);
                }
                await _audit.WriteAsync("Login failed", "Wrong password.", user.Id, user.FullName);
                ModelState.AddModelError(nameof(model.Password), "Invalid username or password.");
                return View(model);
            }

            user.FailedLoginCount = 0;
            user.LockoutEnd = null;
            user.LastLoginAt = AppClock.Now;
            await _audit.WriteAsync("Login", "Signed in.", user.Id, user.FullName);
            await SignInAsync(user);

            if (user.MustChangePassword)
                return RedirectToAction(nameof(ChangePassword));
            return Url.IsLocalUrl(returnUrl) ? LocalRedirect(returnUrl) : RedirectToAction("Index", "Home");
        }

        [HttpPost]
        public async Task<IActionResult> Logout()
        {
            var me = User.ToCurrentUser();
            await _audit.WriteAsync("Logout", "Signed out.", me.Id, me.Name);
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return RedirectToAction(nameof(Login));
        }

        [HttpGet]
        public async Task<IActionResult> ChangePassword()
        {
            var me = User.ToCurrentUser();
            var user = await _context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == me.Id);
            if (user == null) return NotFound();

            return View(new ChangePasswordViewModel
            {
                Profile = ToProfileViewModel(user),
                IsRequired = user.MustChangePassword
            });
        }

        [HttpPost]
        public async Task<IActionResult> ChangePassword(ChangePasswordViewModel model)
        {
            var me = User.ToCurrentUser();
            var user = await _context.Users.FirstOrDefaultAsync(u => u.Id == me.Id);
            if (user == null) return NotFound();
            model.Profile = ToProfileViewModel(user);
            model.IsRequired = user.MustChangePassword;

            if (!ModelState.IsValid) return View(model);

            if (!user.MustChangePassword && string.IsNullOrWhiteSpace(model.CurrentPassword))
            {
                ModelState.AddModelError(nameof(model.CurrentPassword), "Enter your current password.");
                return View(model);
            }

            if (!user.MustChangePassword
                && _hasher.VerifyHashedPassword(user, user.PasswordHash, model.CurrentPassword!)
                    == PasswordVerificationResult.Failed)
            {
                ModelState.AddModelError(nameof(model.CurrentPassword), "The current password is wrong.");
                return View(model);
            }

            if (_hasher.VerifyHashedPassword(user, user.PasswordHash, model.NewPassword)
                != PasswordVerificationResult.Failed)
            {
                ModelState.AddModelError(nameof(model.NewPassword), "Choose a password different from your current password.");
                return View(model);
            }

            var wasRequiredChange = user.MustChangePassword;
            user.PasswordHash = _hasher.HashPassword(user, model.NewPassword);
            user.MustChangePassword = false;
            user.SecurityStamp = Guid.NewGuid().ToString("N");
            user.UpdatedAt = AppClock.Now;
            await _audit.WriteAsync("Change password", "Own password changed.", user.Id, user.FullName);
            await SignInAsync(user);
            TempData["SuccessMessage"] = "Password updated.";
            return wasRequiredChange
                ? RedirectToAction("Index", "Home")
                : RedirectToAction(nameof(ChangePassword));
        }

        [HttpGet]
        public IActionResult AccessDenied() => View();

        private IActionResult Locked(LoginViewModel model, AppUser user)
        {
            var minutes = Math.Max(1, (int)Math.Ceiling((user.LockoutEnd!.Value - AppClock.Now).TotalMinutes));
            ModelState.AddModelError(nameof(model.Password),
                $"Account locked after too many wrong passwords. Try again in {minutes} minute(s).");
            return View(nameof(Login), model);
        }

        private Task SignInAsync(AppUser user)
        {
            var claims = new[]
            {
                new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
                new Claim(ClaimTypes.Name, user.Username),
                new Claim(ClaimTypes.GivenName, user.FullName),
                new Claim(ClaimTypes.Role, user.Role.ToString()),
                new Claim("stamp", user.SecurityStamp),
                new Claim("mustChangePassword", user.MustChangePassword ? "true" : "false")
            };
            var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
            return HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme,
                new ClaimsPrincipal(identity));
        }

        private static AccountProfileViewModel ToProfileViewModel(AppUser user) => new()
        {
            Username = user.Username,
            FullName = user.FullName,
            Role = user.Role
        };
    }
}
