using System.Diagnostics;
using DwccWorkOrderSystem.Models;
using DwccWorkOrderSystem.Services;
using DwccWorkOrderSystem.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DwccWorkOrderSystem.Controllers
{
    public class HomeController : Controller
    {
        private const int RequesterPageSize = 5;
        private readonly IWorkOrderService _workOrders;

        public HomeController(IWorkOrderService workOrders)
        {
            _workOrders = workOrders;
        }

        // Dashboard for the signed-in role
        public async Task<IActionResult> Index(
            string? search, WorkOrderStatus? status, Priority? priority, bool overdue = false, int page = 1)
        {
            var user = User.ToCurrentUser();
            var model = await _workOrders.GetDashboardAsync(user);
            if (user.Role == UserRole.Requester)
            {
                var filter = new WorkOrderFilter
                {
                    Search = search,
                    Status = status,
                    Priority = priority,
                    Overdue = overdue,
                    Page = Math.Max(1, page)
                };
                var statusCounts = await _workOrders.GetStatusCountsAsync(user);
                var (items, total) = await _workOrders.SearchAsync(user, filter, RequesterPageSize);
                var totalPages = (int)Math.Ceiling(total / (double)RequesterPageSize);
                if (totalPages > 0 && filter.Page > totalPages)
                {
                    filter.Page = totalPages;
                    (items, total) = await _workOrders.SearchAsync(user, filter, RequesterPageSize);
                }

                model.RequestList = new WorkOrderListViewModel
                {
                    Items = items,
                    Filter = filter,
                    StatusCounts = statusCounts,
                    AllCount = statusCounts.Values.Sum(),
                    Total = total,
                    TotalPages = totalPages
                };
            }
            return View(model);
        }

        [AllowAnonymous]
        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }
    }
}
