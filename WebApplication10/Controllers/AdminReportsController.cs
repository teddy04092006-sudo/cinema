using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WebApplication10.Infrastructure;
using WebApplication10.Services;

namespace WebApplication10.Controllers
{
    [Authorize(Roles = AppRoles.ManagerUp)]
    [Route("admin/reports")]
    public class AdminReportsController : Controller
    {
        private readonly ReportService _reports;

        public AdminReportsController(ReportService reports)
        {
            _reports = reports;
        }

        private static (DateTime start, DateTime end) Range(DateTime? dateFrom, DateTime? dateTo)
        {
            var t = (dateTo ?? DateTime.Today).Date;
            var f = (dateFrom ?? t.AddDays(-6)).Date;
            if (f > t) (f, t) = (t, f);
            if ((t - f).TotalDays > 366) f = t.AddDays(-366);   // giới hạn một năm để báo cáo không quá nặng
            return (f, t);
        }

        [HttpGet("")]
        public async Task<IActionResult> Index([FromQuery(Name = "from")] DateTime? dateFrom, [FromQuery(Name = "to")] DateTime? dateTo)
        {
            var (f, t) = Range(dateFrom, dateTo);
            return View(await _reports.BuildAsync(f, t));
        }

        // Sổ doanh thu: từng lần bán (+) và từng lần hoàn tiền (−)
        [HttpGet("ledger")]
        public async Task<IActionResult> Ledger([FromQuery(Name = "from")] DateTime? dateFrom, [FromQuery(Name = "to")] DateTime? dateTo, string? type)
        {
            var (f, t) = Range(dateFrom, dateTo);
            return View(await _reports.LedgerAsync(f, t, type));
        }

        [HttpGet("ledger/export")]
        public async Task<IActionResult> ExportLedger([FromQuery(Name = "from")] DateTime? dateFrom, [FromQuery(Name = "to")] DateTime? dateTo)
        {
            var (f, t) = Range(dateFrom, dateTo);
            var bytes = await _reports.ExportLedgerCsvAsync(f, t);
            return File(bytes, "text/csv", $"so-doanh-thu-{f:yyyyMMdd}-{t:yyyyMMdd}.csv");
        }

        [HttpGet("export")]
        public async Task<IActionResult> Export([FromQuery(Name = "from")] DateTime? dateFrom, [FromQuery(Name = "to")] DateTime? dateTo)
        {
            var (f, t) = Range(dateFrom, dateTo);
            var bytes = await _reports.ExportOrdersCsvAsync(f, t);
            return File(bytes, "text/csv", $"don-ve-{f:yyyyMMdd}-{t:yyyyMMdd}.csv");
        }
    }
}
