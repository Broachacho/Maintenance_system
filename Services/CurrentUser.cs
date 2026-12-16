using System.Security.Claims;
using DwccWorkOrderSystem.Models;

namespace DwccWorkOrderSystem.Services
{
    // Small record describing the signed-in user.
    public record CurrentUser(int Id, string Name, UserRole Role);

    public static class CurrentUserExtensions
    {
        public static CurrentUser ToCurrentUser(this ClaimsPrincipal principal) => new(
            int.Parse(principal.FindFirstValue(ClaimTypes.NameIdentifier)!),
            principal.FindFirstValue(ClaimTypes.GivenName) ?? string.Empty,
            Enum.Parse<UserRole>(principal.FindFirstValue(ClaimTypes.Role)!));
    }
}
