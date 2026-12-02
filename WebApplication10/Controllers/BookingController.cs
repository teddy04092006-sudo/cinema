using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WebApplication10.Infrastructure;
using WebApplication10.Models;
using WebApplication10.Services;

namespace WebApplication10.Controllers
{
    /// <summary>Đặt vé online của khách: chọn ghế (AJAX), thanh toán, xem vé. Toàn bộ nghiệp vụ nằm trong OrderService.</summary>
    public class BookingController : Controller
    {
        private readonly CinemaTicketContext _context;
        private readonly SeatLockService _seatLocks;
        private readonly OrderService _orders;
        private readonly PaymentQrService _qr;

        public BookingController(CinemaTicketContext context, SeatLockService seatLocks, OrderService orders,
            PaymentQrService qr)
        {
            _context = context;
            _seatLocks = seatLocks;
            _orders = orders;
            _qr = qr;
        }

        private int CurrentUserId => User.GetUserId();
        // Chỉ Staff được xem/xác nhận đơn của người khác. Manager/Admin không thao tác trên đơn đặt vé.
        private bool IsStaff => User.IsStaffOnly();

        // Quản lý/Admin được XEM chi tiết đơn để giám sát (từ Dashboard), nhưng không được thao tác thay khách.
        private bool CanViewAny => User.IsStaffUp();

        // Link cũ /Booking/SelectShowtime vẫn dùng được, chuyển sang trang chi tiết phim
        public IActionResult SelectShowtime(int movieId, DateTime? selectedDate) =>
            RedirectToActionPermanent("Details", "Movies", new { id = movieId, date = selectedDate?.ToString("yyyy-MM-dd") });

        // 1. Sơ đồ ghế: bấm ghế là giữ ghế ngay bằng AJAX (xem wwwroot/js/seatpicker.js)
        [Authorize(Roles = AppRoles.CustomerOnly)]
        public async Task<IActionResult> SeatMap(int showtimeId)
        {
            var showtime = await _context.Showtimes.AsNoTracking()
                .Include(s => s.Movie)
                .Include(s => s.Room).ThenInclude(r => r.Cinema)
                .FirstOrDefaultAsync(s => s.ShowtimeId == showtimeId);
            if (showtime == null) return NotFound();

            if (showtime.StartTime < DateTime.Now)
            {
                TempData["Error"] = "Suất chiếu này đã bắt đầu, vui lòng chọn suất khác.";
                return RedirectToAction("Details", "Movies", new { id = showtime.MovieId });
            }

            var seats = await _context.Seats.AsNoTracking()
                .Where(s => s.RoomId == showtime.RoomId)
                .OrderBy(s => s.RowNumber).ThenBy(s => s.SeatId)
                .ToListAsync();
            var snap = await _seatLocks.GetSnapshotAsync(showtimeId, CurrentUserId);

            return View(new SeatPickerViewModel
            {
                Showtime = showtime,
                Seats = seats,
                Booked = snap.Booked.ToHashSet(),
                Held = snap.Held.ToHashSet(),
                Mine = snap.Mine.ToHashSet(),
                SecondsLeft = snap.SecondsLeft,
                NextUrl = Url.Action(nameof(Checkout), new { showtimeId })!,
                BackUrl = Url.Action("Details", "Movies", new { id = showtime.MovieId })!
            });
        }

        // 2. Trang thanh toán: ghế đang giữ + F&B + mã khuyến mãi
        [HttpGet, Authorize(Roles = AppRoles.CustomerOnly)]
        public async Task<IActionResult> Checkout(int showtimeId)
        {
            var quote = await _orders.QuoteAsync(showtimeId, CurrentUserId, null, null);
            if (quote == null)
            {
                TempData["Error"] = "Thời gian giữ ghế đã hết. Vui lòng chọn ghế lại!";
                return RedirectToAction(nameof(SeatMap), new { showtimeId });
            }

            var showtime = await _context.Showtimes.AsNoTracking()
                .Include(s => s.Movie).Include(s => s.Room).ThenInclude(r => r.Cinema)
                .FirstAsync(s => s.ShowtimeId == showtimeId);

            var today = DateOnly.FromDateTime(DateTime.Today);
            var walletBalance = await _context.Users.AsNoTracking().Where(u => u.UserId == CurrentUserId)
                .Select(u => u.WalletBalance).FirstOrDefaultAsync();
            return View(new CheckoutViewModel
            {
                WalletBalance = walletBalance,
                Showtime = showtime,
                Lines = quote.Lines,
                Subtotal = quote.TicketSubtotal,
                ExpiresAt = quote.ExpiresAt ?? DateTime.Now,
                Promotions = await _context.Promotions.AsNoTracking()
                    .Where(p => p.Status == "Active" && p.StartDate <= today && p.EndDate >= today && p.Quantity > 0)
                    .ToListAsync(),
                FnbItems = await _context.FnbItems.AsNoTracking().Where(f => f.IsActive)
                    .OrderBy(f => f.Category).ThenBy(f => f.Price).ToListAsync()
            });
        }

        // Báo giá khi khách đổi mã khuyến mãi hoặc số lượng F&B (gọi bằng fetch từ trang thanh toán)
        [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = AppRoles.CustomerOnly)]
        public async Task<IActionResult> ApplyPromo(int showtimeId, string? code, Dictionary<int, int>? fnb)
        {
            var quote = await _orders.QuoteAsync(showtimeId, CurrentUserId, code, fnb);
            if (quote == null) return Json(new { ok = false, message = "Thời gian giữ ghế đã hết." });

            if (!string.IsNullOrWhiteSpace(code) && quote.Promotion == null)
                return Json(new { ok = false, message = quote.PromoError, total = quote.Total });

            return Json(new
            {
                ok = true,
                message = quote.Promotion != null ? "Đã áp dụng mã " + quote.Promotion.PromotionCode : "",
                discount = quote.Discount,
                fnb = quote.FnbTotal,
                total = quote.Total
            });
        }

        // 3. Tạo đơn và chuyển sang trang quét mã QR
        [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = AppRoles.CustomerOnly)]
        public async Task<IActionResult> Pay(int showtimeId, string? paymentMethod, string? promoCode, Dictionary<int, int>? fnb)
        {
            var userId = CurrentUserId;
            var result = await _orders.CreateOrderAsync(new OrderRequest
            {
                ShowtimeId = showtimeId,
                LockOwnerId = userId,
                BuyerId = userId,
                PaymentMethodKey = paymentMethod ?? "",
                PromoCode = promoCode,
                Fnb = fnb,
                Channel = Channels.Online
            });

            if (!result.Ok)
            {
                TempData["Error"] = result.Error;
                return result.BackToSeats
                    ? RedirectToAction(nameof(SeatMap), new { showtimeId })
                    : RedirectToAction(nameof(Checkout), new { showtimeId });
            }

            var booking = result.Booking!;
            return booking.BookingStatus == BookingStatuses.Completed
                ? RedirectToAction(nameof(Confirmation), new { bookingId = booking.BookingId })
                : RedirectToAction(nameof(QrPayment), new { bookingId = booking.BookingId });
        }

        // 3b. Trang quét mã QR chuyển khoản
        [HttpGet, Authorize]
        public async Task<IActionResult> QrPayment(int bookingId)
        {
            var booking = await _context.Bookings
                .Include(b => b.Payment)
                .Include(b => b.OrderItems).ThenInclude(o => o.FnbItem)
                .Include(b => b.Showtime).ThenInclude(s => s.Movie)
                .FirstOrDefaultAsync(b => b.BookingId == bookingId);
            if (booking == null || booking.Payment == null) return NotFound();
            if (booking.UserId != CurrentUserId && !IsStaff) return Forbid();

            if (booking.BookingStatus == BookingStatuses.Completed)
                return RedirectToAction(nameof(Confirmation), new { bookingId });

            if (booking.BookingStatus != BookingStatuses.Pending || booking.ExpiresAt == null || booking.ExpiresAt <= DateTime.Now)
            {
                await _orders.ExpireStaleAsync();
                TempData["Error"] = "Đơn thanh toán đã hết hạn. Vui lòng chọn ghế lại!";
                return RedirectToAction(nameof(SeatMap), new { showtimeId = booking.ShowtimeId });
            }

            ViewBag.Qr = _qr.Build(booking);
            ViewBag.ExpiresAt = booking.ExpiresAt.Value;
            ViewBag.Submitted = booking.Payment.PaymentStatus == PaymentStatuses.Submitted;
            ViewBag.StaffConfirm = IsStaff;   // chỉ nhân viên mới thấy nút "Đã nhận được tiền"
            return View(booking);
        }

        // Trang QR hỏi định kỳ để tự chuyển sang vé khi nhân viên/hệ thống đã xác nhận
        [HttpGet, Authorize]
        public async Task<IActionResult> PaymentStatus(int bookingId)
        {
            var b = await _context.Bookings.AsNoTracking().Where(x => x.BookingId == bookingId)
                .Select(x => new { x.UserId, x.BookingStatus, PayStatus = x.Payment != null ? x.Payment.PaymentStatus : null })
                .FirstOrDefaultAsync();
            if (b == null) return NotFound();
            if (b.UserId != CurrentUserId && !IsStaff) return Forbid();
            return Json(new { status = b.BookingStatus, paymentStatus = b.PayStatus });
        }

        // 3c. Khách báo "Tôi đã chuyển khoản": CHỈ chuyển đơn sang trạng thái chờ nhân viên/quản lý xác nhận.
        // Vé không được phát hành ở bước này.
        [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = AppRoles.CustomerOnly)]
        public async Task<IActionResult> SubmitTransfer(int bookingId)
        {
            var owner = await _context.Bookings.AsNoTracking().Where(b => b.BookingId == bookingId)
                .Select(b => (int?)b.UserId).FirstOrDefaultAsync();
            if (owner == null) return NotFound();
            if (owner != CurrentUserId) return Forbid();

            var result = await _orders.SubmitTransferAsync(bookingId);
            if (!result.Ok)
            {
                TempData["Error"] = result.Error;
                return RedirectToAction(nameof(QrPayment), new { bookingId });
            }
            TempData["SuccessMessage"] = "Đã gửi yêu cầu. Vé sẽ được phát hành ngay khi nhân viên xác nhận đã nhận tiền.";
            return RedirectToAction(nameof(QrPayment), new { bookingId });
        }

        // Nhân viên quầy xác nhận đã thấy tiền về tài khoản (đơn online). Khách hàng không gọi được hành động này.
        [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = AppRoles.StaffOnly)]
        public async Task<IActionResult> ConfirmTransfer(int bookingId)
        {
            var exists = await _context.Bookings.AsNoTracking().AnyAsync(b => b.BookingId == bookingId);
            if (!exists) return NotFound();

            var result = await _orders.ConfirmPaymentAsync(bookingId, CurrentUserId);
            if (!result.Ok)
            {
                TempData["Error"] = result.Error;
                return RedirectToAction(nameof(QrPayment), new { bookingId });
            }
            return RedirectToAction(nameof(Confirmation), new { bookingId });
        }

        // Khách hủy đơn QR chưa thanh toán để nhả ghế ngay
        [HttpPost, ValidateAntiForgeryToken, Authorize]
        public async Task<IActionResult> CancelPending(int bookingId)
        {
            var owner = await _context.Bookings.AsNoTracking().Where(b => b.BookingId == bookingId)
                .Select(b => new { b.UserId, b.ShowtimeId, PayStatus = b.Payment != null ? b.Payment.PaymentStatus : null })
                .FirstOrDefaultAsync();
            if (owner == null) return NotFound();
            if (owner.UserId != CurrentUserId && !IsStaff) return Forbid();
            if (!IsStaff && owner.PayStatus == PaymentStatuses.Submitted)
            {
                // Khách đã báo chuyển tiền: không tự hủy để tránh mất tiền, nhân viên sẽ xử lý.
                TempData["Error"] = "Bạn đã báo chuyển khoản. Vui lòng chờ nhân viên xác nhận hoặc liên hệ quầy để hủy/hoàn tiền.";
                return RedirectToAction(nameof(QrPayment), new { bookingId });
            }

            var result = await _orders.CancelPendingAsync(bookingId);
            TempData[result.Ok ? "SuccessMessage" : "Error"] = result.Ok ? "Đã hủy đơn chưa thanh toán, ghế đã được nhả." : result.Error;
            return RedirectToAction(nameof(SeatMap), new { showtimeId = owner.ShowtimeId });
        }

        // 4. Vé của tôi
        [Authorize(Roles = AppRoles.CustomerOnly)]
        public async Task<IActionResult> MyTickets()
        {
            var nowTs = DateTime.Now;
            var bookings = await _context.Bookings.AsNoTracking()
                .Include(b => b.Payment)
                .Include(b => b.Showtime).ThenInclude(s => s.Movie)
                .Include(b => b.Showtime).ThenInclude(s => s.Room).ThenInclude(r => r.Cinema)
                .Include(b => b.BookingDetails).ThenInclude(d => d.Seat)
                .Where(b => b.UserId == CurrentUserId && b.BookingStatus != BookingStatuses.Expired
                    && !(b.BookingStatus == BookingStatuses.Pending && b.ExpiresAt <= nowTs))
                .OrderByDescending(b => b.BookingDate)
                .ToListAsync();
            return View(bookings);
        }

        // 5. Chi tiết vé (chỉ chủ vé hoặc nhân viên)
        [Authorize]
        public async Task<IActionResult> Confirmation(int bookingId)
        {
            var booking = await _context.Bookings
                .Include(b => b.User)
                .Include(b => b.Showtime).ThenInclude(s => s.Movie)
                .Include(b => b.Showtime).ThenInclude(s => s.Room).ThenInclude(r => r.Cinema)
                .Include(b => b.BookingDetails).ThenInclude(bd => bd.Seat)
                .Include(b => b.BookingDetails).ThenInclude(bd => bd.Ticket)
                .Include(b => b.OrderItems).ThenInclude(o => o.FnbItem)
                .Include(b => b.ChangeRequests)
                .Include(b => b.Payment)
                .AsSplitQuery()
                .FirstOrDefaultAsync(b => b.BookingId == bookingId);

            if (booking == null) return NotFound();
            if (booking.UserId != CurrentUserId && !CanViewAny) return Forbid();

            if (booking.BookingStatus == BookingStatuses.Pending && (booking.UserId == CurrentUserId || IsStaff))
                return RedirectToAction(nameof(QrPayment), new { bookingId });

            // Chỉ khách (chủ đơn) hoặc nhân viên quầy mới được gửi yêu cầu đổi/trả; Quản lý/Admin chỉ duyệt.
            var canRequest = User.IsCustomer() || User.IsStaffOnly();
            var hasPending = booking.ChangeRequests.Any(r => r.Status == ChangeStatuses.Pending);
            ViewBag.CanRequestChange = canRequest && !hasPending && ChangeRequestService.CheckEligibility(booking, DateTime.Now) == null;
            ViewBag.HasPendingRequest = hasPending;
            return View(booking);
        }
    }
}
