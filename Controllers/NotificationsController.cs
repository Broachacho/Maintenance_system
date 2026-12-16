using DwccWorkOrderSystem.Data;
using DwccWorkOrderSystem.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DwccWorkOrderSystem.Controllers
{
    public class NotificationsController : Controller
    {
        private readonly AppDbContext _context;

        public NotificationsController(AppDbContext context)
        {
            _context = context;
        }

        public async Task<IActionResult> Index()
        {
            var me = User.ToCurrentUser();
            var items = await _context.Notifications.AsNoTracking()
                .Where(n => n.UserId == me.Id)
                .OrderByDescending(n => n.CreatedAt).ThenByDescending(n => n.Id)
                .Take(100)
                .ToListAsync();
            return View(items);
        }

        [HttpPost]
        public async Task<IActionResult> Open(int id)
        {
            var me = User.ToCurrentUser();
            var item = await _context.Notifications.FirstOrDefaultAsync(n => n.Id == id && n.UserId == me.Id);
            if (item == null) return NotFound();

            item.IsRead = true;
            await _context.SaveChangesAsync();
            return item.WorkOrderId.HasValue
                ? RedirectToAction("Details", "WorkOrders", new { id = item.WorkOrderId })
                : RedirectToAction(nameof(Index));
        }

        [HttpPost]
        public async Task<IActionResult> MarkAllRead(string? returnUrl)
        {
            var me = User.ToCurrentUser();
            var unread = await _context.Notifications.Where(n => n.UserId == me.Id && !n.IsRead).ToListAsync();
            unread.ForEach(n => n.IsRead = true);
            await _context.SaveChangesAsync();
            return Url.IsLocalUrl(returnUrl)
                ? LocalRedirect(returnUrl!)
                : RedirectToAction(nameof(Index));
        }
    }
}
