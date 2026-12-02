using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WebApplication10.Infrastructure;
using WebApplication10.Models;

namespace WebApplication10.Controllers
{
    [Authorize(Roles = AppRoles.ManagerUp)]
    public class AdminController : Controller
    {
        private readonly CinemaTicketContext _context;

        public AdminController(CinemaTicketContext context)
        {
            _context = context;
        }

        public async Task<IActionResult> Dashboard()
        {
            var now = DateTime.Now;
            var today = DateTime.Today;
            // Doanh thu lấy từ SỔ DOANH THU: bán (+) tính lúc đơn được thanh toán, hoàn tiền (−) tính lúc duyệt hoàn.
            // Doanh thu thuần = tổng cả hai loại dòng. Số đơn/số vé vẫn đếm theo đơn đã thanh toán (Completed).
            var valid = _context.Bookings.AsNoTracking().Where(b => b.BookingStatus == BookingStatuses.Completed);
            var ledger = _context.RevenueTransactions.AsNoTracking();

            var vm = new AdminDashboardViewModel
            {
                RevenueToday = await ledger.Where(r => r.CreatedAt >= today).SumAsync(r => (decimal?)r.Amount) ?? 0,
                RevenueTotal = await ledger.SumAsync(r => (decimal?)r.Amount) ?? 0,
                RefundToday = -(await ledger.Where(r => r.Type == RevenueTypes.Refund && r.CreatedAt >= today).SumAsync(r => (decimal?)r.Amount) ?? 0),
                RefundTotal = -(await ledger.Where(r => r.Type == RevenueTypes.Refund).SumAsync(r => (decimal?)r.Amount) ?? 0),
                BookingCount = await valid.CountAsync(),
                TicketsSold = await _context.BookingDetails.CountAsync(d => d.Booking.BookingStatus == BookingStatuses.Completed),
                PendingChangeRequests = await _context.TicketChangeRequests.CountAsync(r => r.Status == ChangeStatuses.Pending),
                OpenShifts = await _context.Shifts.CountAsync(s => s.Status == ShiftStatuses.Open),
                PendingPayments = await _context.Bookings.CountAsync(b => b.BookingStatus == BookingStatuses.Pending && b.ExpiresAt > now),
                SubmittedPayments = await _context.Bookings.CountAsync(b => b.BookingStatus == BookingStatuses.Pending && b.ExpiresAt > now
                    && b.Payment != null && b.Payment.PaymentStatus == PaymentStatuses.Submitted)
            };

            vm.TopMovies = await _context.BookingDetails.AsNoTracking()
                .Where(d => d.Booking.BookingStatus == BookingStatuses.Completed)
                .GroupBy(d => d.Booking.Showtime.Movie.Title)
                .Select(g => new TopMovie { Title = g.Key, Tickets = g.Count(), Revenue = g.Sum(d => d.Price) })
                .OrderByDescending(x => x.Tickets).Take(5).ToListAsync();

            vm.Recent = await _context.Bookings.AsNoTracking()
                .Where(b => b.BookingStatus != BookingStatuses.Expired)
                .OrderByDescending(b => b.BookingDate).Take(10)
                .Select(b => new RecentBooking
                {
                    BookingId = b.BookingId,
                    Customer = b.User.FullName,
                    Movie = b.Showtime.Movie.Title,
                    Seats = b.BookingDetails.Count,
                    Total = b.TotalAmount,
                    Status = b.BookingStatus,
                    Date = b.BookingDate
                }).ToListAsync();

            var weekStart = today.AddDays(-6);
            var raw = await ledger.Where(r => r.CreatedAt >= weekStart)
                .Select(r => new { r.CreatedAt, r.Amount }).ToListAsync();
            vm.Last7Days = Enumerable.Range(0, 7).Select(i => weekStart.AddDays(i))
                .Select(d => new DayRevenue { Day = d, Amount = raw.Where(r => r.CreatedAt.Date == d).Sum(r => r.Amount) })
                .ToList();

            return View(vm);
        }
    }
}
