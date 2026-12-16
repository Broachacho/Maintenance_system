using System.Security.Claims;
using DwccWorkOrderSystem.Data;
using DwccWorkOrderSystem.Models;
using DwccWorkOrderSystem.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DwccWorkOrderSystem.ViewComponents
{
    public sealed class NotificationMenuViewModel
    {
        public int UnreadCount { get; init; }
        public List<Notification> Items { get; init; } = new();
    }

    public class NotificationMenuViewComponent : ViewComponent
    {
        private readonly AppDbContext _context;

        public NotificationMenuViewComponent(AppDbContext context)
        {
            _context = context;
        }

        public async Task<IViewComponentResult> InvokeAsync()
        {
            var me = ((ClaimsPrincipal)User).ToCurrentUser();
            var userNotifications = _context.Notifications.AsNoTracking()
                .Where(notification => notification.UserId == me.Id);

            var model = new NotificationMenuViewModel
            {
                UnreadCount = await userNotifications.CountAsync(notification => !notification.IsRead),
                Items = await userNotifications
                    .OrderByDescending(notification => notification.CreatedAt)
                    .ThenByDescending(notification => notification.Id)
                    .Take(10)
                    .ToListAsync()
            };

            return View(model);
        }
    }
}
