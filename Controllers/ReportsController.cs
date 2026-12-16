using System.Text;
using DwccWorkOrderSystem.Data;
using DwccWorkOrderSystem.Models;
using DwccWorkOrderSystem.Services;
using DwccWorkOrderSystem.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DwccWorkOrderSystem.Controllers
{
    [Authorize(Roles = "Admin")]
    public class ReportsController : Controller
    {
        private readonly IReportService _reports;
        private readonly IAuditService _audit;
        private readonly AppDbContext _context;

        public ReportsController(IReportService reports, IAuditService audit, AppDbContext context)
        {
            _reports = reports;
            _audit = audit;
            _context = context;
        }

        public async Task<IActionResult> Index(
            ReportType type, DateTime? from, DateTime? to, int? categoryId, int? locationId)
        {
            return View(await BuildAsync(type, from, to, categoryId, locationId));
        }

        public async Task<IActionResult> Csv(
            ReportType type, DateTime? from, DateTime? to, int? categoryId, int? locationId)
        {
            var report = await BuildAsync(type, from, to, categoryId, locationId);
            var me = User.ToCurrentUser();
            await _audit.WriteAsync("Export report",
                $"{report.Table.Title}, {report.From:yyyy-MM-dd} to {report.To:yyyy-MM-dd}", me.Id, me.Name);

            // The byte order mark lets Excel read accented letters correctly.
            var bytes = Encoding.UTF8.GetPreamble()
                .Concat(Encoding.UTF8.GetBytes(_reports.ToCsv(report.Table))).ToArray();
            return File(bytes, "text/csv", $"{type}_{report.From:yyyyMMdd}_{report.To:yyyyMMdd}.csv");
        }

        private async Task<ReportViewModel> BuildAsync(
            ReportType type, DateTime? from, DateTime? to, int? categoryId, int? locationId)
        {
            if (!Enum.IsDefined(type)) type = ReportType.Completed;
            var end = (to ?? AppClock.Today).Date;
            var start = (from ?? new DateTime(end.Year, end.Month, 1)).Date;
            if (start > end) (start, end) = (end, start);
            if (end.Year > 9000) end = AppClock.Today;

            return new ReportViewModel
            {
                Type = type,
                From = start,
                To = end,
                CategoryId = categoryId,
                LocationId = locationId,
                Categories = await _context.Categories.AsNoTracking()
                    .Where(c => c.IsActive || (categoryId.HasValue && c.Id == categoryId.Value))
                    .OrderBy(c => c.Name)
                    .ToListAsync(),
                Locations = await _context.Locations.AsNoTracking()
                    .Where(l => l.IsActive || (locationId.HasValue && l.Id == locationId.Value))
                    .OrderBy(l => l.Name)
                    .ToListAsync(),
                GeneratedAt = AppClock.Now,
                Table = await _reports.BuildAsync(type, start, end, categoryId, locationId)
            };
        }
    }
}
