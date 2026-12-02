using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WebApplication10.Infrastructure;
using WebApplication10.Services;

namespace WebApplication10.Controllers.Api
{
    /// <summary>
    /// Giữ ghế bằng AJAX. Trang chọn ghế gọi:
    ///   GET    /api/v1/showtimes/{id}/seats               trạng thái ghế hiện tại
    ///   POST   /api/v1/showtimes/{id}/seats/{seatId}/lock giữ một ghế
    ///   DELETE /api/v1/showtimes/{id}/seats/{seatId}/lock nhả một ghế
    ///   DELETE /api/v1/showtimes/{id}/seats               nhả tất cả ghế của mình
    /// Các lệnh ghi cần header RequestVerificationToken (chống CSRF).
    /// </summary>
    [ApiController]
    [Authorize(Roles = AppRoles.CustomerOrStaff)]
    [Route("api/v1/showtimes/{showtimeId:int}/seats")]
    public class SeatsApiController : ControllerBase
    {
        private readonly SeatLockService _locks;

        public SeatsApiController(SeatLockService locks)
        {
            _locks = locks;
        }

        [HttpGet]
        public async Task<IActionResult> Get(int showtimeId)
        {
            var snap = await _locks.GetSnapshotAsync(showtimeId, User.GetUserId());
            return Ok(snap);
        }

        [HttpPost("{seatId:int}/lock")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Lock(int showtimeId, int seatId)
        {
            var result = await _locks.LockAsync(showtimeId, seatId, User.GetUserId());
            if (!result.Ok) return Conflict(new { ok = false, message = result.Message });
            return Ok(new { ok = true, secondsLeft = result.SecondsLeft });
        }

        [HttpDelete("{seatId:int}/lock")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Unlock(int showtimeId, int seatId)
        {
            await _locks.ReleaseAsync(showtimeId, seatId, User.GetUserId());
            var snap = await _locks.GetSnapshotAsync(showtimeId, User.GetUserId());
            return Ok(new { ok = true, secondsLeft = snap.SecondsLeft });
        }

        [HttpDelete]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UnlockAll(int showtimeId)
        {
            await _locks.ReleaseAllAsync(showtimeId, User.GetUserId());
            return Ok(new { ok = true });
        }
    }
}
