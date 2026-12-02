using System.Data;
using Microsoft.EntityFrameworkCore;
using WebApplication10.Infrastructure;
using WebApplication10.Models;

namespace WebApplication10.Services
{
    public class SeatSnapshot
    {
        public List<int> Booked { get; set; } = new();
        public List<int> Held { get; set; } = new();
        public List<int> Mine { get; set; } = new();

        /// <summary>Số giây còn lại của lần giữ ghế (tính theo đồng hồ máy chủ); null nếu chưa giữ ghế nào.</summary>
        public int? SecondsLeft { get; set; }
    }

    public class SeatLockResult
    {
        public bool Ok { get; set; }
        public string? Message { get; set; }
        public int? SecondsLeft { get; set; }

        public static SeatLockResult Fail(string message) => new() { Ok = false, Message = message };
    }

    /// <summary>Giữ ghế tạm thời (5 phút) bằng AJAX. Mọi thao tác chạy trong giao dịch Serializable và có chỉ mục duy nhất làm chốt chặn.</summary>
    public class SeatLockService
    {
        private readonly CinemaTicketContext _db;
        private readonly ILogger<SeatLockService> _logger;

        public SeatLockService(CinemaTicketContext db, ILogger<SeatLockService> logger)
        {
            _db = db;
            _logger = logger;
        }

        public async Task<SeatSnapshot> GetSnapshotAsync(int showtimeId, int userId)
        {
            var now = DateTime.Now;

            var booked = await _db.BookingDetails.AsNoTracking()
                .Occupying(now)
                .Where(d => d.Booking.ShowtimeId == showtimeId)
                .Select(d => d.SeatId)
                .ToListAsync();

            var locks = await _db.SeatLocks.AsNoTracking()
                .Where(l => l.ShowtimeId == showtimeId && l.LockStatus == LockStatuses.Locked && l.ExpiresAt > now)
                .Select(l => new { l.SeatId, l.UserId, l.ExpiresAt })
                .ToListAsync();

            var snap = new SeatSnapshot
            {
                Booked = booked,
                Held = locks.Where(l => l.UserId != userId).Select(l => l.SeatId).ToList(),
                Mine = locks.Where(l => l.UserId == userId).Select(l => l.SeatId).ToList()
            };

            var mine = locks.Where(l => l.UserId == userId).ToList();
            if (mine.Count > 0)
                snap.SecondsLeft = (int)Math.Max(0, (mine.Min(l => l.ExpiresAt) - now).TotalSeconds);
            return snap;
        }

        public async Task<SeatLockResult> LockAsync(int showtimeId, int seatId, int userId)
        {
            var showtime = await _db.Showtimes.AsNoTracking().FirstOrDefaultAsync(s => s.ShowtimeId == showtimeId);
            if (showtime == null) return SeatLockResult.Fail("Suất chiếu không tồn tại.");
            if (showtime.StartTime <= DateTime.Now) return SeatLockResult.Fail("Suất chiếu này đã bắt đầu.");

            var seatOk = await _db.Seats.AnyAsync(s => s.SeatId == seatId && s.RoomId == showtime.RoomId);
            if (!seatOk) return SeatLockResult.Fail("Ghế không hợp lệ.");

            await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            try
            {
                var now = DateTime.Now;

                // Khóa cũ đã quá hạn của ghế này: đánh dấu hết hạn để nhường chỗ
                var stale = await _db.SeatLocks
                    .Where(l => l.ShowtimeId == showtimeId && l.SeatId == seatId
                        && l.LockStatus == LockStatuses.Locked && l.ExpiresAt <= now)
                    .ToListAsync();
                foreach (var l in stale) l.LockStatus = LockStatuses.Expired;

                var sold = await _db.BookingDetails.Occupying(now)
                    .AnyAsync(d => d.Booking.ShowtimeId == showtimeId && d.SeatId == seatId);
                if (sold) return SeatLockResult.Fail("Ghế này đã có người đặt.");

                var active = await _db.SeatLocks
                    .FirstOrDefaultAsync(l => l.ShowtimeId == showtimeId && l.SeatId == seatId
                        && l.LockStatus == LockStatuses.Locked && l.ExpiresAt > now);
                if (active != null)
                {
                    if (active.UserId != userId) return SeatLockResult.Fail("Ghế này đang được người khác giữ.");
                    return new SeatLockResult { Ok = true, SecondsLeft = (int)Math.Max(0, (active.ExpiresAt - now).TotalSeconds) };
                }

                var mine = await _db.SeatLocks
                    .Where(l => l.ShowtimeId == showtimeId && l.UserId == userId
                        && l.LockStatus == LockStatuses.Locked && l.ExpiresAt > now)
                    .ToListAsync();
                if (mine.Count >= Pricing.MaxSeats)
                    return SeatLockResult.Fail($"Bạn chỉ được giữ tối đa {Pricing.MaxSeats} ghế mỗi lần.");

                // Đồng hồ 5 phút bắt đầu từ ghế đầu tiên và không bị kéo dài khi chọn thêm ghế
                var expires = mine.Count > 0 ? mine.Min(l => l.ExpiresAt) : now.AddMinutes(Pricing.HoldMinutes);

                _db.SeatLocks.Add(new SeatLock
                {
                    ShowtimeId = showtimeId,
                    SeatId = seatId,
                    UserId = userId,
                    LockedAt = now,
                    ExpiresAt = expires,
                    LockStatus = LockStatuses.Locked
                });

                await _db.SaveChangesAsync();
                await tx.CommitAsync();
                return new SeatLockResult { Ok = true, SecondsLeft = (int)Math.Max(0, (expires - now).TotalSeconds) };
            }
            catch (DbUpdateException ex)
            {
                _logger.LogInformation(ex, "Hai người cùng giữ ghế {SeatId} suất {ShowtimeId}", seatId, showtimeId);
                return SeatLockResult.Fail("Ghế vừa có người khác chọn, vui lòng chọn ghế khác.");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi khi giữ ghế {SeatId} suất {ShowtimeId}", seatId, showtimeId);
                return SeatLockResult.Fail("Không thể giữ ghế lúc này, vui lòng thử lại.");
            }
        }

        public async Task ReleaseAsync(int showtimeId, int seatId, int userId)
        {
            await _db.SeatLocks
                .Where(l => l.ShowtimeId == showtimeId && l.SeatId == seatId && l.UserId == userId
                    && l.LockStatus == LockStatuses.Locked)
                .ExecuteUpdateAsync(s => s.SetProperty(l => l.LockStatus, LockStatuses.Released));
        }

        public async Task ReleaseAllAsync(int showtimeId, int userId)
        {
            await _db.SeatLocks
                .Where(l => l.ShowtimeId == showtimeId && l.UserId == userId && l.LockStatus == LockStatuses.Locked)
                .ExecuteUpdateAsync(s => s.SetProperty(l => l.LockStatus, LockStatuses.Released));
        }

        public Task<List<SeatLock>> ActiveLocksAsync(int showtimeId, int userId)
        {
            var now = DateTime.Now;
            return _db.SeatLocks.Include(l => l.Seat)
                .Where(l => l.ShowtimeId == showtimeId && l.UserId == userId
                    && l.LockStatus == LockStatuses.Locked && l.ExpiresAt > now)
                .ToListAsync();
        }
    }
}
