using DwccWorkOrderSystem.Data;
using DwccWorkOrderSystem.Models;
using DwccWorkOrderSystem.Services;
using DwccWorkOrderSystem.ViewModels;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DwccWorkOrderSystem.Controllers
{
    [Authorize(Roles = "Admin")]
    public class AdminController : Controller
    {
        private readonly AppDbContext _context;
        private readonly IPasswordHasher<AppUser> _hasher;
        private readonly IAuditService _audit;

        public AdminController(AppDbContext context, IPasswordHasher<AppUser> hasher, IAuditService audit)
        {
            _context = context;
            _hasher = hasher;
            _audit = audit;
        }

        // ----- Users -----

        public async Task<IActionResult> Users(string? search, UserRole? role, string? status, int page = 1)
        {
            const int pageSize = 10;
            var now = AppClock.Now;
            var allUsers = _context.Users.AsNoTracking().Where(u => u.Role != UserRole.Admin);
            var activeCount = await allUsers.CountAsync(u => u.IsActive
                && (!u.LockoutEnd.HasValue || u.LockoutEnd <= now));
            var lockedCount = await allUsers.CountAsync(u => u.IsActive && u.LockoutEnd > now);
            var query = BuildUserQuery(search, role, status, now);
            var totalCount = await query.CountAsync();
            var totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)pageSize));
            page = Math.Clamp(page, 1, totalPages);

            return View(new UserListViewModel
            {
                Items = await query.OrderBy(u => u.FullName).ThenBy(u => u.Id)
                    .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(),
                Search = search,
                Role = role,
                Status = status,
                Page = page,
                TotalPages = totalPages,
                TotalCount = totalCount,
                ActiveCount = activeCount,
                LockedCount = lockedCount
            });
        }

        [HttpGet]
        public async Task<IActionResult> ExportUsers(string? search, UserRole? role, string? status)
        {
            var users = await BuildUserQuery(search, role, status, AppClock.Now)
                .OrderBy(u => u.FullName).ThenBy(u => u.Id).ToListAsync();
            var csv = new StringBuilder();
            csv.AppendLine("Name,Username / ID,Role,Status,Last Active");
            foreach (var user in users)
            {
                csv.AppendLine(string.Join(",", new[]
                {
                    CsvCell(user.FullName),
                    CsvCell(user.Username),
                    CsvCell(user.Role.ToString()),
                    CsvCell(UserStatus(user, AppClock.Now)),
                    CsvCell(user.LastLoginAt?.ToString("yyyy-MM-dd HH:mm") ?? string.Empty)
                }));
            }

            var me = User.ToCurrentUser();
            await _audit.WriteAsync("Export users", $"{users.Count} user account(s).", me.Id, me.Name);
            var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(csv.ToString())).ToArray();
            return File(bytes, "text/csv", $"users_{AppClock.Today:yyyyMMdd}.csv");
        }

        [HttpGet]
        public async Task<IActionResult> UserForm(int? id)
        {
            if (id == null) return View(new UserFormViewModel());
            var user = await _context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == id);
            if (user == null || user.Role == UserRole.Admin) return NotFound();
            return View(new UserFormViewModel
            {
                Id = user.Id,
                Username = user.Username,
                FullName = user.FullName,
                Role = user.Role,
                CanRetainAdminRole = user.Role == UserRole.Admin,
                IsActive = user.IsActive,
                RequirePasswordChange = user.MustChangePassword
            });
        }

        [HttpPost]
        public async Task<IActionResult> UserForm(UserFormViewModel model)
        {
            var isNew = model.Id == 0;
            var username = (model.Username ?? string.Empty).Trim();
            var existingUser = isNew
                ? null
                : await _context.Users.FirstOrDefaultAsync(u => u.Id == model.Id);
            if (!isNew && existingUser == null) return NotFound();
            if (existingUser?.Role == UserRole.Admin) return NotFound();
            model.CanRetainAdminRole = existingUser?.Role == UserRole.Admin;

            if (isNew && string.IsNullOrWhiteSpace(model.Password))
                ModelState.AddModelError(nameof(model.Password), "Set a password for the new account.");
            if (model.Role == UserRole.Admin && (isNew || existingUser!.Role != UserRole.Admin))
                ModelState.AddModelError(nameof(model.Role), "Admin access cannot be assigned from this form.");
            if (await _context.Users.AnyAsync(u => u.Username == username && u.Id != model.Id))
                ModelState.AddModelError(nameof(model.Username), "That username is already used.");
            if (model.Id == User.ToCurrentUser().Id && (model.Role != UserRole.Admin || !model.IsActive))
                ModelState.AddModelError(string.Empty, "You cannot remove your own Admin access.");
            if (model.Id == User.ToCurrentUser().Id && !string.IsNullOrWhiteSpace(model.Password))
                ModelState.AddModelError(nameof(model.Password), "Use Account & Security to change your own password.");
            if (!ModelState.IsValid) return View(model);

            var user = existingUser ?? new AppUser { CreatedAt = AppClock.Now };
            var nextMustChangePassword = isNew
                ? model.RequirePasswordChange
                : existingUser!.MustChangePassword || !string.IsNullOrWhiteSpace(model.Password);
            var accessChanged = !isNew && (user.Role != model.Role || user.IsActive != model.IsActive
                                           || user.MustChangePassword != nextMustChangePassword
                                           || !string.IsNullOrWhiteSpace(model.Password));
            user.Username = username;
            user.FullName = model.FullName.Trim();
            user.Role = model.Role!.Value;
            user.IsActive = model.IsActive;
            user.MustChangePassword = nextMustChangePassword;
            user.UpdatedAt = isNew ? null : AppClock.Now;
            if (!string.IsNullOrWhiteSpace(model.Password))
            {
                user.PasswordHash = _hasher.HashPassword(user, model.Password);
                user.FailedLoginCount = 0;
                user.LockoutEnd = null;
            }
            // Editing your own account must not sign you out.
            if (accessChanged && user.Id != User.ToCurrentUser().Id)
                user.SecurityStamp = Guid.NewGuid().ToString("N");
            if (isNew) _context.Users.Add(user);

            var me = User.ToCurrentUser();
            _audit.Add(isNew ? "Create user" : "Update user",
                $"{user.Username} ({user.Role}, {(user.IsActive ? "active" : "inactive")})", me.Id, me.Name);
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = isNew ? "Account created." : "Account updated.";
            return RedirectToAction(nameof(Users));
        }

        [HttpGet]
        public async Task<IActionResult> ResetPassword(int id)
        {
            var user = await _context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == id);
            if (user == null || user.Role == UserRole.Admin) return NotFound();
            return View(new ResetUserPasswordViewModel { UserId = user.Id, FullName = user.FullName });
        }

        [HttpPost]
        public async Task<IActionResult> ResetPassword(ResetUserPasswordViewModel model)
        {
            var user = await _context.Users.FirstOrDefaultAsync(u => u.Id == model.UserId);
            if (user == null || user.Role == UserRole.Admin) return NotFound();
            model.FullName = user.FullName;
            if (!ModelState.IsValid) return View(model);

            user.PasswordHash = _hasher.HashPassword(user, model.TemporaryPassword);
            user.MustChangePassword = true;
            user.SecurityStamp = Guid.NewGuid().ToString("N");
            user.FailedLoginCount = 0;
            user.LockoutEnd = null;
            user.UpdatedAt = AppClock.Now;

            var me = User.ToCurrentUser();
            _audit.Add("Reset user password", $"{user.Username} must change password at next login.", me.Id, me.Name);
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = $"Temporary password set for {user.FullName}. They must change it at next login.";
            return RedirectToAction(nameof(Users));
        }

        // ----- Locations and categories -----

        public async Task<IActionResult> Locations() => View(new LookupPageViewModel
        {
            Title = "DWCC Locations",
            SaveAction = nameof(SaveLocation),
            Rows = await _context.Locations.AsNoTracking().OrderBy(l => l.Name)
                .Select(l => new LookupRow(l.Id, l.Name, l.IsActive, l.UpdatedAt)).ToListAsync()
        });

        public async Task<IActionResult> Categories()
        {
            var categories = await _context.Categories.AsNoTracking().OrderBy(c => c.Name).ToListAsync();
            return View(new LookupPageViewModel
            {
                Title = "Work Categories",
                SaveAction = nameof(SaveCategory),
                Rows = categories.Select(c =>
                    new LookupRow(c.Id, c.Name, c.IsActive, c.UpdatedAt, CategoryType(c.Name))).ToList()
            });
        }

        [HttpPost]
        public async Task<IActionResult> SaveLocation(int id, string? name, bool isActive)
        {
            name = name?.Trim();
            if (!ValidName(name)) return RedirectToAction(nameof(Locations));
            if (await _context.Locations.AnyAsync(l => l.Name == name && l.Id != id))
            {
                TempData["ErrorMessage"] = "That location already exists.";
                return RedirectToAction(nameof(Locations));
            }

            var item = id == 0 ? new Location() : await _context.Locations.FirstOrDefaultAsync(l => l.Id == id);
            if (item == null) return NotFound();
            item.Name = name!;
            item.IsActive = isActive;
            item.UpdatedAt = AppClock.Now;
            if (id == 0) _context.Locations.Add(item);
            await SaveLookupAsync(id == 0 ? "Add location" : "Update location", item.Name, item.IsActive);
            return RedirectToAction(nameof(Locations));
        }

        [HttpPost]
        public async Task<IActionResult> DeleteLocation(int id)
        {
            var item = await _context.Locations.FirstOrDefaultAsync(l => l.Id == id);
            if (item == null) return NotFound();
            if (await _context.WorkOrders.AnyAsync(w => w.LocationId == id))
            {
                TempData["ErrorMessage"] = "This location is used by existing work orders and cannot be deleted. Deactivate it instead.";
                return RedirectToAction(nameof(Locations));
            }

            _context.Locations.Remove(item);
            var me = User.ToCurrentUser();
            _audit.Add("Delete location", item.Name, me.Id, me.Name);
            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = "Location deleted.";
            return RedirectToAction(nameof(Locations));
        }

        [HttpPost]
        public async Task<IActionResult> SaveCategory(int id, string? name, bool isActive)
        {
            name = name?.Trim();
            if (!ValidName(name)) return RedirectToAction(nameof(Categories));
            if (await _context.Categories.AnyAsync(c => c.Name == name && c.Id != id))
            {
                TempData["ErrorMessage"] = "That category already exists.";
                return RedirectToAction(nameof(Categories));
            }

            var item = id == 0 ? new Category() : await _context.Categories.FirstOrDefaultAsync(c => c.Id == id);
            if (item == null) return NotFound();
            item.Name = name!;
            item.IsActive = isActive;
            item.UpdatedAt = AppClock.Now;
            if (id == 0) _context.Categories.Add(item);
            await SaveLookupAsync(id == 0 ? "Add category" : "Update category", item.Name, item.IsActive);
            return RedirectToAction(nameof(Categories));
        }

        [HttpPost]
        public async Task<IActionResult> DeleteCategory(int id)
        {
            var item = await _context.Categories.FirstOrDefaultAsync(c => c.Id == id);
            if (item == null) return NotFound();
            if (await _context.WorkOrders.AnyAsync(w => w.CategoryId == id))
            {
                TempData["ErrorMessage"] = "This category is used by existing work orders and cannot be deleted. Deactivate it instead.";
                return RedirectToAction(nameof(Categories));
            }

            _context.Categories.Remove(item);
            var me = User.ToCurrentUser();
            _audit.Add("Delete category", item.Name, me.Id, me.Name);
            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = "Category deleted.";
            return RedirectToAction(nameof(Categories));
        }

        // ----- Audit log -----

        public async Task<IActionResult> AuditLogs(
            string? search, int? userId, string? actionName,
            DateTime? fromDate, DateTime? toDate, int page = 1)
        {
            const int pageSize = 10;
            if (!fromDate.HasValue && !toDate.HasValue)
            {
                fromDate = AppClock.Today;
                toDate = AppClock.Today;
            }
            fromDate = fromDate?.Date;
            toDate = toDate?.Date;
            var dateError = fromDate.HasValue && toDate.HasValue && fromDate > toDate
                ? "The From date must be on or before the To date."
                : null;
            var query = BuildAuditQuery(search, userId, actionName, fromDate, toDate);
            var totalCount = await query.CountAsync();
            var totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)pageSize));
            page = Math.Clamp(page, 1, totalPages);
            return View(new AuditLogViewModel
            {
                Search = search,
                UserId = userId,
                ActionName = actionName,
                FromDate = fromDate,
                ToDate = toDate,
                DateError = dateError,
                Users = await _context.Users.AsNoTracking().OrderBy(u => u.FullName)
                    .Select(u => new AuditUserOption(u.Id, u.FullName, u.Role)).ToListAsync(),
                Actions = await _context.AuditLogs.AsNoTracking().Select(a => a.Action)
                    .Distinct().OrderBy(action => action).ToListAsync(),
                Page = page,
                TotalPages = totalPages,
                TotalCount = totalCount,
                Items = await query.OrderByDescending(a => a.CreatedAt).ThenByDescending(a => a.Id)
                    .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync()
            });
        }

        [HttpGet]
        public async Task<IActionResult> ExportAuditLogs(
            string? search, int? userId, string? actionName,
            DateTime? fromDate, DateTime? toDate)
        {
            if (!fromDate.HasValue && !toDate.HasValue)
            {
                fromDate = AppClock.Today;
                toDate = AppClock.Today;
            }
            fromDate = fromDate?.Date;
            toDate = toDate?.Date;
            if (fromDate.HasValue && toDate.HasValue && fromDate > toDate)
                return BadRequest("The From date must be on or before the To date.");

            var entries = await BuildAuditQuery(search, userId, actionName, fromDate, toDate)
                .OrderByDescending(a => a.CreatedAt).ThenByDescending(a => a.Id).ToListAsync();
            var csv = new StringBuilder();
            csv.AppendLine("Timestamp,User,Action,Details,IP Address");
            foreach (var entry in entries)
            {
                csv.AppendLine(string.Join(",", new[]
                {
                    CsvCell(entry.CreatedAt.ToString("yyyy-MM-dd HH:mm:ss")),
                    CsvCell(entry.UserName),
                    CsvCell(entry.Action),
                    CsvCell(entry.Details),
                    CsvCell(entry.IpAddress)
                }));
            }

            var me = User.ToCurrentUser();
            await _audit.WriteAsync("Export audit log", $"{entries.Count} log entry/entries.", me.Id, me.Name);
            var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(csv.ToString())).ToArray();
            return File(bytes, "text/csv", $"audit-log_{AppClock.Today:yyyyMMdd}.csv");
        }

        private bool ValidName(string? name)
        {
            if (!string.IsNullOrEmpty(name) && name.Length <= 100) return true;
            TempData["ErrorMessage"] = "Enter a name of up to 100 characters.";
            return false;
        }

        private IQueryable<AuditLog> BuildAuditQuery(
            string? search, int? userId, string? actionName, DateTime? fromDate, DateTime? toDate)
        {
            var query = _context.AuditLogs.AsNoTracking();
            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim();
                query = query.Where(a => a.UserName.Contains(term)
                    || a.Action.Contains(term)
                    || a.Details.Contains(term)
                    || (a.IpAddress != null && a.IpAddress.Contains(term)));
            }
            if (userId.HasValue)
                query = query.Where(a => a.UserId == userId.Value);
            if (!string.IsNullOrWhiteSpace(actionName))
                query = query.Where(a => a.Action == actionName);

            if (fromDate.HasValue)
                query = query.Where(a => a.CreatedAt >= fromDate.Value);
            if (toDate.HasValue && toDate.Value < DateTime.MaxValue.Date)
                query = query.Where(a => a.CreatedAt < toDate.Value.AddDays(1));
            return query;
        }

        private static string CategoryType(string name)
        {
            var normalized = name.Trim().ToLowerInvariant();
            if (normalized.Contains("air conditioning") || normalized.Contains("ventilation"))
                return "AC / Ventilation";
            if (normalized.Contains("carpentry"))
                return "Carpentry & Wood";
            if (normalized.Contains("electrical"))
                return "Electrical";
            if (normalized.Contains("grounds"))
                return "Tree / Landscaping";
            if (normalized.Contains("plumbing"))
                return "Pipe / Faucet";
            return normalized == "painting" ? "Painting" : "Other";
        }

        private IQueryable<AppUser> BuildUserQuery(string? search, UserRole? role, string? status, DateTime now)
        {
            var query = _context.Users.AsNoTracking().Where(u => u.Role != UserRole.Admin);
            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim();
                query = query.Where(u => u.FullName.Contains(term)
                    || u.Username.Contains(term));
            }

            if (role.HasValue && Enum.IsDefined(role.Value))
                query = query.Where(u => u.Role == role.Value);

            return status?.Trim().ToLowerInvariant() switch
            {
                "active" => query.Where(u => u.IsActive && (!u.LockoutEnd.HasValue || u.LockoutEnd <= now)),
                "locked" => query.Where(u => u.IsActive && u.LockoutEnd > now),
                "inactive" => query.Where(u => !u.IsActive),
                _ => query
            };
        }

        private static string UserStatus(AppUser user, DateTime now) =>
            !user.IsActive ? "Inactive" : user.LockoutEnd > now ? "Locked" : "Active";

        private static string CsvCell(string? value)
        {
            var safeValue = value ?? string.Empty;
            if (safeValue.Length > 0 && "=+-@".Contains(safeValue[0]))
                safeValue = "'" + safeValue;
            return $"\"{safeValue.Replace("\"", "\"\"")}\"";
        }

        private async Task SaveLookupAsync(string action, string name, bool active)
        {
            var me = User.ToCurrentUser();
            _audit.Add(action, $"{name} ({(active ? "active" : "inactive")})", me.Id, me.Name);
            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = "Saved.";
        }
    }
}
