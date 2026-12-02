using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WebApplication10.Infrastructure;
using WebApplication10.Models;
using WebApplication10.Services;

namespace WebApplication10.Controllers
{
    /// <summary>Khách (hoặc nhân viên thay khách) gửi yêu cầu đổi suất / trả vé. Việc duyệt do ManagerController đảm nhiệm.</summary>
    [Authorize(Roles = AppRoles.CustomerOrStaff)]
    public class ChangesController : Controller
    {
        private readonly CinemaTicketContext _context;
        private readonly ChangeRequestService _changes;

        public ChangesController(CinemaTicketContext context, ChangeRequestService changes)
        {
            _context = context;
            _changes = changes;
        }

        private int Me => User.GetUserId();

        private Task<Booking?> LoadBooking(int bookingId) => _context.Bookings
            .Include(b => b.User)
            .Include(b => b.Showtime).ThenInclude(s => s.Movie)
            .Include(b => b.Showtime).ThenInclude(s => s.Room).ThenInclude(r => r.Cinema)
            .Include(b => b.BookingDetails).ThenInclude(d => d.Seat)
            .Include(b => b.BookingDetails).ThenInclude(d => d.Ticket)
            .Include(b => b.ChangeRequests)
            .AsSplitQuery()
            .FirstOrDefaultAsync(b => b.BookingId == bookingId);

        [HttpGet]
        public async Task<IActionResult> Create(int bookingId, string? type)
        {
            var booking = await LoadBooking(bookingId);
            if (booking == null) return NotFound();
            if (booking.UserId != Me && !User.IsStaffOnly()) return Forbid();

            var problem = ChangeRequestService.CheckEligibility(booking, DateTime.Now);
            if (problem == null && booking.ChangeRequests.Any(r => r.Status == ChangeStatuses.Pending))
                problem = "Đơn này đã có một yêu cầu đang chờ duyệt.";
            ViewBag.Problem = problem;
            ViewBag.Type = type == ChangeTypes.Exchange ? ChangeTypes.Exchange : ChangeTypes.Refund;
            ViewBag.Options = problem == null ? await _changes.ExchangeOptionsAsync(booking) : new List<Showtime>();
            return View(booking);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(int bookingId, string type, string? reason, int? newShowtimeId)
        {
            var owner = await _context.Bookings.AsNoTracking().Where(b => b.BookingId == bookingId)
                .Select(b => (int?)b.UserId).FirstOrDefaultAsync();
            if (owner == null) return NotFound();
            if (owner != Me && !User.IsStaffOnly()) return Forbid();

            var result = await _changes.CreateAsync(bookingId, Me, type, reason, newShowtimeId);
            if (!result.Ok)
            {
                TempData["Error"] = result.Error;
                return RedirectToAction(nameof(Create), new { bookingId, type });
            }

            TempData["SuccessMessage"] = "Đã gửi yêu cầu. Quản lý sẽ xem xét và vé chỉ thay đổi sau khi được duyệt.";
            return RedirectToAction(nameof(Mine));
        }

        // Yêu cầu của tôi (khách) hoặc do tôi gửi (nhân viên)
        public async Task<IActionResult> Mine()
        {
            var list = await _context.TicketChangeRequests.AsNoTracking()
                .Include(r => r.NewShowtime).ThenInclude(s => s!.Room).ThenInclude(rm => rm.Cinema)
                .Include(r => r.Booking).ThenInclude(b => b.Showtime).ThenInclude(s => s.Movie)
                .Where(r => r.RequestedById == Me || r.Booking.UserId == Me)
                .OrderByDescending(r => r.RequestedAt).ToListAsync();
            return View(list);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Withdraw(int requestId)
        {
            var result = await _changes.WithdrawAsync(requestId, Me, User.IsStaffOnly());
            TempData[result.Ok ? "SuccessMessage" : "Error"] = result.Ok ? "Đã rút lại yêu cầu." : result.Error;
            return RedirectToAction(nameof(Mine));
        }
    }
}
