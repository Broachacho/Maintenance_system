using DwccWorkOrderSystem.Models;
using DwccWorkOrderSystem.ViewModels;

namespace DwccWorkOrderSystem.Services
{
    public interface IWorkOrderService
    {
        Task<(List<WorkOrder> Items, int Total)> SearchAsync(CurrentUser user, WorkOrderFilter filter, int pageSize);
        Task<Dictionary<WorkOrderStatus, int>> GetStatusCountsAsync(CurrentUser user);
        Task<StaffTaskSummary> GetStaffTaskSummaryAsync(CurrentUser user);
        Task<WorkOrder?> GetAsync(int id, CurrentUser user);
        Task<List<WorkOrder>> FindDuplicatesAsync(WorkOrderFormViewModel model);
        Task<WorkOrder> CreateAsync(WorkOrderFormViewModel model, CurrentUser user);

        // Each action returns null on success, or a message explaining why it was not allowed.
        Task<string?> UpdateAsync(int id, WorkOrderFormViewModel model, CurrentUser user);
        Task<string?> CancelAsync(int id, CurrentUser user);
        Task<string?> AcceptAsync(int id, DateTime targetDate, string? remarks, CurrentUser user);
        Task<string?> StartAsync(int id, CurrentUser user);
        Task<string?> AddProgressAsync(int id, string note, CurrentUser user);
        Task<string?> CompleteAsync(int id, string remarks, decimal hours, CurrentUser user);
        Task<string?> RateAsync(int id, int rating, string? comment, CurrentUser user);

        Task<List<StaffWorkload>> GetWorkloadAsync();
        Task<DashboardViewModel> GetDashboardAsync(CurrentUser user);
    }
}
