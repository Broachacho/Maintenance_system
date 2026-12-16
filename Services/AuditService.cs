using DwccWorkOrderSystem.Data;
using DwccWorkOrderSystem.Models;

namespace DwccWorkOrderSystem.Services
{
    public class AuditService : IAuditService
    {
        private readonly AppDbContext _context;
        private readonly IHttpContextAccessor _httpContextAccessor;

        public AuditService(AppDbContext context, IHttpContextAccessor httpContextAccessor)
        {
            _context = context;
            _httpContextAccessor = httpContextAccessor;
        }

        public void Add(string action, string details, int? userId, string userName)
        {
            _context.AuditLogs.Add(new AuditLog
            {
                Action = action,
                Details = details.Length > 500 ? details[..500] : details,
                UserId = userId,
                UserName = userName,
                IpAddress = GetClientIpAddress(),
                CreatedAt = AppClock.Now
            });
        }

        public async Task WriteAsync(string action, string details, int? userId, string userName)
        {
            Add(action, details, userId, userName);
            await _context.SaveChangesAsync();
        }

        private string? GetClientIpAddress()
        {
            var address = _httpContextAccessor.HttpContext?.Connection.RemoteIpAddress;
            if (address?.IsIPv4MappedToIPv6 == true)
                address = address.MapToIPv4();
            return address?.ToString();
        }
    }
}
