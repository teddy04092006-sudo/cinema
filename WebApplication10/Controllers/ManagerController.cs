using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WebApplication10.Infrastructure;
using WebApplication10.Models;
using WebApplication10.Services;

namespace WebApplication10.Controllers
{
    /// <summary>Duyệt yêu cầu đổi/trả vé và xem các ca làm việc. Chỉ Manager và Admin.</summary>
    [Authorize(Roles = AppRoles.ManagerUp)]
    public class ManagerController : Controller
    {
        private readonly CinemaTicketContext _context;
        private readonly ChangeRequestService _changes;

        public ManagerController(CinemaTicketContext context, ChangeRequestService changes)
        {
            _context = context;
            _changes = changes;
        }

        public async Task<IActionResult> Requests(string? status)
        {
            status = status is ChangeStatuses.Approved or ChangeStatuses.Rejected or ChangeStatuses.Cancelled ? status : ChangeStatuses.Pending;
            ViewBag.Status = status;

            var list = await _context.TicketChangeRequests.AsNoTracking()
                .Include(r => r.RequestedBy)
                .Include(r => r.ReviewedBy)
                .Include(r => r.NewShowtime).ThenInclude(s => s!.Room).ThenInclude(rm => rm.Cinema)
                .Include(r => r.Booking).ThenInclude(b => b.User)
                .Include(r => r.Booking).ThenInclude(b => b.Showtime).ThenInclude(s => s.Movie)
                .Include(r => r.Booking).ThenInclude(b => b.Showtime).ThenInclude(s => s.Room)
                .Include(r => r.Booking).ThenInclude(b => b.BookingDetails).ThenInclude(d => d.Seat)
                .Where(r => r.Status == status)
                .OrderBy(r => r.RequestedAt)
                .Take(100)
                .ToListAsync();
            return View(list);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Approve(int requestId, string? note)
        {
            var result = await _changes.ApproveAsync(requestId, User.GetUserId(), note);
            TempData[result.Ok ? "SuccessMessage" : "Error"] = result.Ok
                ? (result.Request!.RequestType == ChangeTypes.Refund
                    ? (result.Request.RefundMethod == RefundMethods.Wallet
                        ? $"Đã duyệt trả vé, hoàn {result.Request.RefundAmount:N0} đ vào Ví AOV của khách (mã {result.Request.RefundTransactionCode})."
                        : $"Đã duyệt trả vé, hoàn {result.Request.RefundAmount:N0} đ cho khách trực tiếp tại quầy.")
                    : "Đã duyệt đổi suất, ghế mới đã được xếp và vé gửi lại cho khách.")
                : result.Error;
            return RedirectToAction(nameof(Requests));
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Reject(int requestId, string? note)
        {
            var result = await _changes.RejectAsync(requestId, User.GetUserId(), note);
            TempData[result.Ok ? "SuccessMessage" : "Error"] = result.Ok ? "Đã từ chối yêu cầu." : result.Error;
            return RedirectToAction(nameof(Requests));
        }

        public async Task<IActionResult> Shifts()
        {
            var list = await _context.Shifts.AsNoTracking().Include(s => s.Staff)
                .OrderByDescending(s => s.OpenedAt).Take(60).ToListAsync();
            return View(list);
        }
    }
}
