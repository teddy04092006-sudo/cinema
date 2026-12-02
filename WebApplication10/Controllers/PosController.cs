using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WebApplication10.Infrastructure;
using WebApplication10.Models;
using WebApplication10.Services;

namespace WebApplication10.Controllers
{
    /// <summary>Bán vé tại quầy. Nhân viên phải mở ca trước; đơn POS gắn với nhân viên và ca đó, khách vãng lai dùng tài khoản hệ thống.</summary>
    [Authorize(Roles = AppRoles.StaffOnly)]
    public class PosController : Controller
    {
        public const string WalkInEmail = "walkin@pos.local";

        private readonly CinemaTicketContext _context;
        private readonly SeatLockService _seatLocks;
        private readonly OrderService _orders;
        private readonly ShiftService _shifts;
        private readonly PaymentQrService _qr;

        public PosController(CinemaTicketContext context, SeatLockService seatLocks, OrderService orders,
            ShiftService shifts, PaymentQrService qr)
        {
            _context = context;
            _seatLocks = seatLocks;
            _orders = orders;
            _shifts = shifts;
            _qr = qr;
        }

        private int Me => User.GetUserId();

        private async Task<Shift?> RequireShift()
        {
            var shift = await _shifts.GetOpenAsync(Me);
            if (shift == null) TempData["Error"] = "Bạn cần mở ca trước khi bán vé tại quầy.";
            return shift;
        }

        // Chọn suất chiếu (mặc định hôm nay)
        public async Task<IActionResult> Index(DateTime? date)
        {
            var shift = await RequireShift();
            if (shift == null) return RedirectToAction("Shift", "Staff");

            var day = (date ?? DateTime.Today).Date;
            if (day < DateTime.Today) day = DateTime.Today;
            var next = day.AddDays(1);
            var now = DateTime.Now;

            var showtimes = await _context.Showtimes.AsNoTracking()
                .Include(s => s.Movie).Include(s => s.Room).ThenInclude(r => r.Cinema)
                .Where(s => s.StartTime >= day && s.StartTime < next && s.StartTime > now && s.Movie.IsActive)
                .OrderBy(s => s.StartTime)
                .ToListAsync();

            var ids = showtimes.Select(s => s.ShowtimeId).ToList();
            var occupied = (await _context.BookingDetails.Occupying(now)
                    .Where(d => ids.Contains(d.Booking.ShowtimeId))
                    .GroupBy(d => d.Booking.ShowtimeId)
                    .Select(g => new { Id = g.Key, Count = g.Count() }).ToListAsync())
                .ToDictionary(x => x.Id, x => x.Count);

            return View(new PosIndexViewModel
            {
                Shift = shift,
                Date = day,
                Groups = showtimes.GroupBy(s => s.MovieId)
                    .Select(g => new PosShowtimeGroup { Movie = g.First().Movie, Showtimes = g.ToList() })
                    .OrderBy(g => g.Movie.Title).ToList(),
                FreeSeats = showtimes.ToDictionary(s => s.ShowtimeId, s => Math.Max(0, s.Room.Capacity - occupied.GetValueOrDefault(s.ShowtimeId)))
            });
        }

        public async Task<IActionResult> Seats(int showtimeId)
        {
            if (await RequireShift() == null) return RedirectToAction("Shift", "Staff");

            var showtime = await _context.Showtimes.AsNoTracking()
                .Include(s => s.Movie).Include(s => s.Room).ThenInclude(r => r.Cinema)
                .FirstOrDefaultAsync(s => s.ShowtimeId == showtimeId);
            if (showtime == null) return NotFound();
            if (showtime.StartTime <= DateTime.Now)
            {
                TempData["Error"] = "Suất chiếu này đã bắt đầu.";
                return RedirectToAction(nameof(Index));
            }

            var seats = await _context.Seats.AsNoTracking().Where(s => s.RoomId == showtime.RoomId)
                .OrderBy(s => s.RowNumber).ThenBy(s => s.SeatId).ToListAsync();
            var snap = await _seatLocks.GetSnapshotAsync(showtimeId, Me);

            return View(new SeatPickerViewModel
            {
                Showtime = showtime,
                Seats = seats,
                Booked = snap.Booked.ToHashSet(),
                Held = snap.Held.ToHashSet(),
                Mine = snap.Mine.ToHashSet(),
                SecondsLeft = snap.SecondsLeft,
                NextUrl = Url.Action(nameof(Checkout), new { showtimeId })!,
                BackUrl = Url.Action(nameof(Index))!,
                NextLabel = "Tiếp tục: bắp nước và thanh toán",
                IsPos = true
            });
        }

        public async Task<IActionResult> Checkout(int showtimeId)
        {
            if (await RequireShift() == null) return RedirectToAction("Shift", "Staff");

            var quote = await _orders.QuoteAsync(showtimeId, Me, null, null);
            if (quote == null)
            {
                TempData["Error"] = "Thời gian giữ ghế đã hết. Vui lòng chọn ghế lại!";
                return RedirectToAction(nameof(Seats), new { showtimeId });
            }

            var showtime = await _context.Showtimes.AsNoTracking()
                .Include(s => s.Movie).Include(s => s.Room).ThenInclude(r => r.Cinema)
                .FirstAsync(s => s.ShowtimeId == showtimeId);

            var today = DateOnly.FromDateTime(DateTime.Today);
            return View(new CheckoutViewModel
            {
                IsPos = true,
                Showtime = showtime,
                Lines = quote.Lines,
                Subtotal = quote.TicketSubtotal,
                ExpiresAt = quote.ExpiresAt ?? DateTime.Now,
                Promotions = await _context.Promotions.AsNoTracking()
                    .Where(p => p.Status == "Active" && p.StartDate <= today && p.EndDate >= today && p.Quantity > 0).ToListAsync(),
                FnbItems = await _context.FnbItems.AsNoTracking().Where(f => f.IsActive)
                    .OrderBy(f => f.Category).ThenBy(f => f.Price).ToListAsync()
            });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Pay(int showtimeId, string? paymentMethod, string? promoCode,
            string? contactEmail, Dictionary<int, int>? fnb)
        {
            var shift = await RequireShift();
            if (shift == null) return RedirectToAction("Shift", "Staff");

            var walkIn = await _context.Users.AsNoTracking().Where(u => u.Email == WalkInEmail)
                .Select(u => (int?)u.UserId).FirstOrDefaultAsync();
            if (walkIn == null)
            {
                TempData["Error"] = "Thiếu tài khoản khách tại quầy. Hãy khởi động lại ứng dụng để hệ thống tạo lại.";
                return RedirectToAction(nameof(Checkout), new { showtimeId });
            }

            if (!string.IsNullOrWhiteSpace(contactEmail) && !new System.ComponentModel.DataAnnotations.EmailAddressAttribute().IsValid(contactEmail.Trim()))
            {
                TempData["Error"] = "Email nhận vé không hợp lệ.";
                return RedirectToAction(nameof(Checkout), new { showtimeId });
            }

            var result = await _orders.CreateOrderAsync(new OrderRequest
            {
                ShowtimeId = showtimeId,
                LockOwnerId = Me,
                BuyerId = walkIn.Value,
                PaymentMethodKey = paymentMethod ?? "",
                PromoCode = promoCode,
                Fnb = fnb,
                Channel = Channels.Pos,
                StaffId = Me,
                ShiftId = shift.ShiftId,
                ContactEmail = contactEmail
            });

            if (!result.Ok)
            {
                TempData["Error"] = result.Error;
                return result.BackToSeats
                    ? RedirectToAction(nameof(Seats), new { showtimeId })
                    : RedirectToAction(nameof(Checkout), new { showtimeId });
            }

            var booking = result.Booking!;
            return booking.BookingStatus == BookingStatuses.Completed
                ? RedirectToAction(nameof(Receipt), new { bookingId = booking.BookingId })
                : RedirectToAction(nameof(QrPayment), new { bookingId = booking.BookingId });
        }

        public async Task<IActionResult> QrPayment(int bookingId)
        {
            var booking = await _context.Bookings
                .Include(b => b.Payment)
                .Include(b => b.OrderItems).ThenInclude(o => o.FnbItem)
                .Include(b => b.Showtime).ThenInclude(s => s.Movie)
                .FirstOrDefaultAsync(b => b.BookingId == bookingId && b.Channel == Channels.Pos);
            if (booking == null || booking.Payment == null) return NotFound();

            if (booking.BookingStatus == BookingStatuses.Completed)
                return RedirectToAction(nameof(Receipt), new { bookingId });
            if (booking.BookingStatus != BookingStatuses.Pending || booking.ExpiresAt == null || booking.ExpiresAt <= DateTime.Now)
            {
                await _orders.ExpireStaleAsync();
                TempData["Error"] = "Đơn QR đã hết hạn thanh toán.";
                return RedirectToAction(nameof(Index));
            }

            ViewBag.Qr = _qr.Build(booking);
            ViewBag.ExpiresAt = booking.ExpiresAt.Value;
            return View(booking);
        }

        // Nhân viên xác nhận đã thấy tiền về tài khoản
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> ConfirmTransfer(int bookingId)
        {
            var result = await _orders.ConfirmPaymentAsync(bookingId, Me);
            if (!result.Ok)
            {
                TempData["Error"] = result.Error;
                return RedirectToAction(nameof(QrPayment), new { bookingId });
            }
            return RedirectToAction(nameof(Receipt), new { bookingId });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> CancelOrder(int bookingId)
        {
            var result = await _orders.CancelPendingAsync(bookingId);
            TempData[result.Ok ? "SuccessMessage" : "Error"] = result.Ok ? "Đã hủy đơn chưa thanh toán." : result.Error;
            return RedirectToAction(nameof(Index));
        }

        public async Task<IActionResult> Receipt(int bookingId)
        {
            var booking = await _context.Bookings
                .Include(b => b.User)
                .Include(b => b.Staff)
                .Include(b => b.Showtime).ThenInclude(s => s.Movie)
                .Include(b => b.Showtime).ThenInclude(s => s.Room).ThenInclude(r => r.Cinema)
                .Include(b => b.BookingDetails).ThenInclude(d => d.Seat)
                .Include(b => b.BookingDetails).ThenInclude(d => d.Ticket)
                .Include(b => b.OrderItems).ThenInclude(o => o.FnbItem)
                .Include(b => b.Payment)
                .AsSplitQuery()
                .FirstOrDefaultAsync(b => b.BookingId == bookingId);
            if (booking == null) return NotFound();
            return View(booking);
        }
    }
}
