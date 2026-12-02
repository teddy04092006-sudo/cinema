using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WebApplication10.Infrastructure;
using WebApplication10.Models;
using WebApplication10.Services;

namespace WebApplication10.Controllers
{
    /// <summary>Khu làm việc của nhân viên quầy: ca làm việc, soát vé, đơn chờ thanh toán, tra cứu vé.</summary>
    [Authorize(Roles = AppRoles.StaffUp)]
    public class StaffController : Controller
    {
        private readonly CinemaTicketContext _context;
        private readonly ShiftService _shifts;
        private readonly OrderService _orders;

        public StaffController(CinemaTicketContext context, ShiftService shifts, OrderService orders)
        {
            _context = context;
            _shifts = shifts;
            _orders = orders;
        }

        private int Me => User.GetUserId();

        // ----- Ca làm việc -----
        [Authorize(Roles = AppRoles.StaffOnly)]
        public async Task<IActionResult> Shift()
        {
            var open = await _shifts.GetOpenAsync(Me);
            if (open != null) ViewBag.Totals = await _shifts.ComputeTotalsAsync(open.ShiftId);

            ViewBag.History = await _context.Shifts.AsNoTracking()
                .Where(s => s.StaffId == Me && s.Status == ShiftStatuses.Closed)
                .OrderByDescending(s => s.ClosedAt).Take(10).ToListAsync();
            return View(open);
        }

        [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = AppRoles.StaffOnly)]
        public async Task<IActionResult> OpenShift(decimal openingCash)
        {
            var result = await _shifts.OpenAsync(Me, openingCash);
            if (!result.Ok) TempData["Error"] = result.Error;
            else TempData["SuccessMessage"] = "Đã mở ca. Chúc bạn làm việc tốt!";
            return result.Ok ? RedirectToAction("Index", "Pos") : RedirectToAction(nameof(Shift));
        }

        [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = AppRoles.StaffOnly)]
        public async Task<IActionResult> CloseShift(int shiftId, decimal countedCash, string? note)
        {
            var result = await _shifts.CloseAsync(shiftId, Me, countedCash, note);
            if (!result.Ok)
            {
                TempData["Error"] = result.Error;
                return RedirectToAction(nameof(Shift));
            }
            TempData["SuccessMessage"] = "Đã đóng ca. Biên bản đóng ca bên dưới.";
            return RedirectToAction(nameof(ShiftDetail), new { id = shiftId });
        }

        public async Task<IActionResult> ShiftDetail(int id)
        {
            var shift = await _context.Shifts.AsNoTracking().Include(s => s.Staff).FirstOrDefaultAsync(s => s.ShiftId == id);
            if (shift == null) return NotFound();
            if (shift.StaffId != Me && !User.IsManagerUp()) return Forbid();

            ViewBag.Orders = await _context.Bookings.AsNoTracking()
                .Where(b => b.ShiftId == id && b.BookingStatus == BookingStatuses.Completed)
                .Include(b => b.Payment)
                .Include(b => b.Showtime).ThenInclude(s => s.Movie)
                .Include(b => b.BookingDetails)
                .OrderBy(b => b.BookingDate).ToListAsync();
            return View(shift);
        }

        // ----- Soát vé -----
        public IActionResult Scan() => View();

        // ----- Đơn đang chờ thanh toán -----
        public async Task<IActionResult> Pending()
        {
            var now = DateTime.Now;
            var list = await _context.Bookings.AsNoTracking()
                .Include(b => b.User).Include(b => b.Payment)
                .Include(b => b.Showtime).ThenInclude(s => s.Movie)
                .Include(b => b.BookingDetails)
                .Where(b => b.BookingStatus == BookingStatuses.Pending && b.ExpiresAt > now)
                .ToListAsync();

            // Đơn khách đã báo chuyển khoản (cần xử lý) lên trước, trong nhóm đó đơn nào sắp hết hạn xếp trước
            list = list
                .OrderByDescending(b => b.Payment?.PaymentStatus == PaymentStatuses.Submitted)
                .ThenBy(b => b.ExpiresAt)
                .ToList();
            return View(list);
        }

        // Số đơn chờ, dùng cho huy hiệu trên thanh công cụ và tự làm mới trang "Đơn chờ thanh toán"
        [HttpGet]
        public async Task<IActionResult> PendingCount()
        {
            var now = DateTime.Now;
            var rows = await _context.Bookings.AsNoTracking()
                .Where(b => b.BookingStatus == BookingStatuses.Pending && b.ExpiresAt > now)
                .Select(b => b.Payment != null ? b.Payment.PaymentStatus : null)
                .ToListAsync();
            return Json(new
            {
                total = rows.Count,
                submitted = rows.Count(s => s == PaymentStatuses.Submitted)
            });
        }

        // Staff/Manager/Admin đã đối chiếu sao kê và thấy tiền: đây là bước duy nhất phát hành vé cho đơn chuyển khoản.
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> ConfirmPending(int bookingId)
        {
            var result = await _orders.ConfirmPaymentAsync(bookingId, Me);
            TempData[result.Ok ? "SuccessMessage" : "Error"] = result.Ok ? $"Đã xác nhận thanh toán đơn #{bookingId} và phát hành vé." : result.Error;
            return RedirectToAction(nameof(Pending));
        }

        // Chưa thấy tiền: trả đơn về trạng thái "chưa chuyển khoản" để khách chuyển lại (ghế vẫn được giữ)
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> RejectPending(int bookingId)
        {
            var result = await _orders.RejectTransferAsync(bookingId);
            TempData[result.Ok ? "SuccessMessage" : "Error"] = result.Ok ? $"Đã báo khách đơn #{bookingId} chưa nhận được tiền. Khách có thể chuyển lại." : result.Error;
            return RedirectToAction(nameof(Pending));
        }

        // Hủy hẳn đơn chờ thanh toán (nhả ghế, trả lại lượt khuyến mãi)
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> CancelPending(int bookingId)
        {
            var result = await _orders.CancelPendingAsync(bookingId);
            TempData[result.Ok ? "SuccessMessage" : "Error"] = result.Ok ? $"Đã hủy đơn #{bookingId}, ghế đã được nhả." : result.Error;
            return RedirectToAction(nameof(Pending));
        }

        // ----- Tra cứu theo mã đơn hoặc mã vé -----
        public async Task<IActionResult> Lookup(string? q)
        {
            ViewBag.Q = q;
            if (string.IsNullOrWhiteSpace(q)) return View((Booking?)null);

            var key = q.Trim();
            IQueryable<Booking> baseQuery = _context.Bookings.AsNoTracking()
                .Include(b => b.User).Include(b => b.Payment)
                .Include(b => b.Showtime).ThenInclude(s => s.Movie)
                .Include(b => b.BookingDetails).ThenInclude(d => d.Seat)
                .Include(b => b.BookingDetails).ThenInclude(d => d.Ticket);

            Booking? booking;
            if (int.TryParse(key.TrimStart('#'), out var id))
                booking = await baseQuery.FirstOrDefaultAsync(b => b.BookingId == id);
            else
            {
                var code = key.ToUpperInvariant();
                booking = await baseQuery.FirstOrDefaultAsync(b => b.BookingDetails.Any(d => d.Ticket != null && d.Ticket.TicketCode == code)
                    || (b.Payment != null && b.Payment.TransactionCode == code));
            }

            if (booking == null) TempData["Error"] = "Không tìm thấy đơn hoặc vé khớp \"" + key + "\".";
            return View(booking);
        }
    }
}
