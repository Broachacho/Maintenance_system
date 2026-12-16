using DwccWorkOrderSystem.ViewModels;

namespace DwccWorkOrderSystem.Services
{
    public interface IReportService
    {
        Task<ReportTable> BuildAsync(
            ReportType type, DateTime from, DateTime to, int? categoryId = null, int? locationId = null);
        string ToCsv(ReportTable table);
    }
}
