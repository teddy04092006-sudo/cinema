using System.Data;
using Microsoft.EntityFrameworkCore;
using WebApplication10.Infrastructure;
using WebApplication10.Models;

namespace WebApplication10.Services
{
    public class ChangeResult
    {
        public bool Ok { get; set; }
        public string? Error { get; set; }
        public TicketChangeRequest? Request { get; set; }
        public static ChangeResult Fail(string e) => new() { Error = e };
    }

    /// <summary>
    /// Đổi suất / trả vé. Khách hoặc nhân viên chỉ GỬI YÊU CẦU; vé chỉ thật sự bị đổi hoặc hoàn khi Manager (hoặc Admin) duyệt.
    /// </summary>
    public class ChangeRequestService
    {
        private const int MinMinutesBeforeNewShowtime = 30;

        private readonly CinemaTicketContext _db;
        private readonly EmailQueue _emailQueue;
        private readonly ILogger<ChangeRequestService> _logger;

        public ChangeRequestService(CinemaTicketContext db, EmailQueue emailQueue, ILogger<ChangeRequestService> logger)
        {
            _db = db;
            _emailQueue = emailQueue;
            _logger = logger;
        }

        private IQueryable<Booking> BookingGraph() => _db.Bookings
            .Include(b => b.Showtime)
            .Include(b => b.Payment)
            .Include(b => b.BookingDetails).ThenInclude(d => d.Ticket)
            .Include(b => b.BookingDetails).ThenInclude(d => d.Seat);

        /// <summary>Điều kiện để GỬI yêu cầu: đơn đã thanh toán, vé chưa dùng, còn ít nhất 2 tiếng trước giờ chiếu.</summary>
        public static string? CheckEligibility(Booking booking, DateTime now)
        {
            if (booking.BookingStatus != BookingStatuses.Completed)
                return "Chỉ đổi hoặc trả được vé của đơn đã thanh toán.";
            if (booking.BookingDetails.Any(d => d.Ticket?.TicketStatus != TicketStatuses.Valid))
                return "Đơn có vé đã sử dụng hoặc đã hủy nên không thể đổi/trả.";
            if (booking.Showtime.StartTime <= now.AddHours(Pricing.CancelBeforeHours))
                return $"Chỉ đổi hoặc trả vé trước giờ chiếu ít nhất {Pricing.CancelBeforeHours} tiếng.";
            return null;
        }

        /// <summary>Các suất cùng phim, còn xa giờ chiếu, để khách chọn khi muốn đổi suất.</summary>
        public async Task<List<Showtime>> ExchangeOptionsAsync(Booking booking)
        {
            var earliest = DateTime.Now.AddMinutes(MinMinutesBeforeNewShowtime);
            return await _db.Showtimes.AsNoTracking()
                .Include(s => s.Room).ThenInclude(r => r.Cinema)
                .Where(s => s.MovieId == booking.Showtime.MovieId && s.ShowtimeId != booking.ShowtimeId && s.StartTime > earliest)
                .OrderBy(s => s.StartTime).ThenBy(s => s.RoomId)
                .Take(60)
                .ToListAsync();
        }

        public async Task<ChangeResult> CreateAsync(int bookingId, int requesterId, string type, string? reason, int? newShowtimeId)
        {
            if (type != ChangeTypes.Refund && type != ChangeTypes.Exchange) return ChangeResult.Fail("Loại yêu cầu không hợp lệ.");
            reason = reason?.Trim();
            if (string.IsNullOrEmpty(reason) || reason.Length < 5) return ChangeResult.Fail("Vui lòng nhập lý do (ít nhất 5 ký tự).");
            if (reason.Length > 500) return ChangeResult.Fail("Lý do tối đa 500 ký tự.");

            var booking = await BookingGraph().FirstOrDefaultAsync(b => b.BookingId == bookingId);
            if (booking == null) return ChangeResult.Fail("Không tìm thấy đơn.");

            var now = DateTime.Now;
            var problem = CheckEligibility(booking, now);
            if (problem != null) return ChangeResult.Fail(problem);

            if (await _db.TicketChangeRequests.AnyAsync(r => r.BookingId == bookingId && r.Status == ChangeStatuses.Pending))
                return ChangeResult.Fail("Đơn này đã có một yêu cầu đang chờ duyệt.");

            if (type == ChangeTypes.Exchange)
            {
                if (newShowtimeId == null) return ChangeResult.Fail("Vui lòng chọn suất chiếu muốn đổi sang.");
                var target = await _db.Showtimes.FirstOrDefaultAsync(s => s.ShowtimeId == newShowtimeId);
                var targetError = ValidateTarget(booking, target, now);
                if (targetError != null) return ChangeResult.Fail(targetError);

                var (_, planError) = await PlanExchangeAsync(booking, target!);
                if (planError != null) return ChangeResult.Fail(planError);
            }

            var req = new TicketChangeRequest
            {
                BookingId = bookingId,
                RequestType = type,
                Reason = reason,
                NewShowtimeId = type == ChangeTypes.Exchange ? newShowtimeId : null,
                Status = ChangeStatuses.Pending,
                RequestedById = requesterId,
                RequestedAt = now
            };
            _db.TicketChangeRequests.Add(req);
            await _db.SaveChangesAsync();
            return new ChangeResult { Ok = true, Request = req };
        }

        public async Task<ChangeResult> WithdrawAsync(int requestId, int userId, bool isStaff)
        {
            var req = await _db.TicketChangeRequests.Include(r => r.Booking).FirstOrDefaultAsync(r => r.RequestId == requestId);
            if (req == null) return ChangeResult.Fail("Không tìm thấy yêu cầu.");
            if (!isStaff && req.RequestedById != userId && req.Booking.UserId != userId) return ChangeResult.Fail("Bạn không có quyền với yêu cầu này.");
            if (req.Status != ChangeStatuses.Pending) return ChangeResult.Fail("Yêu cầu này đã được xử lý.");

            req.Status = ChangeStatuses.Cancelled;
            req.ReviewedAt = DateTime.Now;
            await _db.SaveChangesAsync();
            return new ChangeResult { Ok = true, Request = req };
        }

        public async Task<ChangeResult> RejectAsync(int requestId, int managerId, string? note)
        {
            var req = await _db.TicketChangeRequests.FirstOrDefaultAsync(r => r.RequestId == requestId);
            if (req == null) return ChangeResult.Fail("Không tìm thấy yêu cầu.");
            if (req.Status != ChangeStatuses.Pending) return ChangeResult.Fail("Yêu cầu này đã được xử lý.");

            req.Status = ChangeStatuses.Rejected;
            req.ReviewedById = managerId;
            req.ReviewedAt = DateTime.Now;
            req.ReviewNote = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
            await _db.SaveChangesAsync();
            return new ChangeResult { Ok = true, Request = req };
        }

        public async Task<ChangeResult> ApproveAsync(int requestId, int managerId, string? note)
        {
            await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            try
            {
                var req = await _db.TicketChangeRequests.Include(r => r.NewShowtime)
                    .FirstOrDefaultAsync(r => r.RequestId == requestId);
                if (req == null) return ChangeResult.Fail("Không tìm thấy yêu cầu.");
                if (req.Status != ChangeStatuses.Pending) return ChangeResult.Fail("Yêu cầu này đã được xử lý.");

                var booking = await BookingGraph().FirstAsync(b => b.BookingId == req.BookingId);
                var now = DateTime.Now;

                // Lúc duyệt chỉ cần suất chưa chiếu và vé chưa dùng; khách không bị phạt vì quản lý duyệt chậm
                if (booking.BookingStatus != BookingStatuses.Completed
                    || booking.BookingDetails.Any(d => d.Ticket?.TicketStatus != TicketStatuses.Valid)
                    || booking.Showtime.StartTime <= now)
                    return ChangeResult.Fail("Đơn không còn đủ điều kiện (đã chiếu, đã dùng vé hoặc đã hoàn). Hãy từ chối yêu cầu.");

                if (req.RequestType == ChangeTypes.Refund)
                {
                    booking.BookingStatus = BookingStatuses.Refunded;
                    foreach (var d in booking.BookingDetails)
                        if (d.Ticket != null) d.Ticket.TicketStatus = TicketStatuses.Cancelled;
                    if (booking.Payment != null) booking.Payment.PaymentStatus = PaymentStatuses.Refunded;
                    if (booking.PromotionId != null)
                        await _db.Promotions.Where(p => p.PromotionId == booking.PromotionId)
                            .ExecuteUpdateAsync(s => s.SetProperty(p => p.Quantity, p => p.Quantity + 1));

                    // Hoàn tiền thật: đơn online cộng vào Ví AOV của khách, đơn mua tại quầy hoàn trực tiếp ở quầy.
                    // Mọi thứ (đổi trạng thái, cộng ví, lịch sử ví, sổ doanh thu) nằm trong cùng một transaction.
                    var amount = booking.TotalAmount;
                    var refundCode = "HT" + Guid.NewGuid().ToString("N")[..10].ToUpperInvariant();

                    if (booking.Channel == Channels.Online)
                    {
                        if (amount > 0)
                        {
                            await _db.Users.Where(u => u.UserId == booking.UserId)
                                .ExecuteUpdateAsync(s => s.SetProperty(u => u.WalletBalance, u => u.WalletBalance + amount));
                            var balanceAfter = await _db.Users.AsNoTracking().Where(u => u.UserId == booking.UserId)
                                .Select(u => u.WalletBalance).FirstAsync();
                            _db.WalletTransactions.Add(new WalletTransaction
                            {
                                UserId = booking.UserId,
                                Amount = amount,
                                Type = WalletTypes.Refund,
                                BookingId = booking.BookingId,
                                Request = req,
                                BalanceAfter = balanceAfter,
                                CreatedAt = now,
                                Code = refundCode,
                                Note = $"Hoàn tiền trả vé đơn #{booking.BookingId}"
                            });
                        }
                        req.RefundMethod = RefundMethods.Wallet;
                    }
                    else
                    {
                        req.RefundMethod = RefundMethods.Counter;
                    }

                    req.RefundAmount = amount;
                    req.RefundTransactionCode = amount > 0 ? refundCode : null;
                    req.RefundedAt = now;

                    // Sổ doanh thu: một dòng Refund mang số âm, tính theo ngày duyệt hoàn (không phải ngày đặt vé)
                    Ledger.RecordRefund(_db, booking, amount, booking.Payment?.PaymentMethod ?? "", now, managerId,
                        $"Hoàn tiền đơn #{booking.BookingId} ({RefundMethods.Label(req.RefundMethod)})");
                }
                else
                {
                    var target = req.NewShowtime;
                    var targetError = ValidateTarget(booking, target, now);
                    if (targetError != null) return ChangeResult.Fail(targetError);

                    var (plan, planError) = await PlanExchangeAsync(booking, target!);
                    if (planError != null || plan == null) return ChangeResult.Fail(planError ?? "Không xếp được ghế ở suất mới.");

                    foreach (var (detail, seat) in plan)
                    {
                        detail.Seat = seat;
                        detail.SeatId = seat.SeatId;
                    }
                    booking.Showtime = target!;
                    booking.ShowtimeId = target!.ShowtimeId;
                }

                req.Status = ChangeStatuses.Approved;
                req.ReviewedById = managerId;
                req.ReviewedAt = now;
                req.ReviewNote = string.IsNullOrWhiteSpace(note) ? null : note.Trim();

                await _db.SaveChangesAsync();
                await tx.CommitAsync();

                if (req.RequestType == ChangeTypes.Exchange) _emailQueue.Enqueue(booking.BookingId); // gửi lại vé với suất/ghế mới
                return new ChangeResult { Ok = true, Request = req };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi khi duyệt yêu cầu đổi/trả {RequestId}", requestId);
                return ChangeResult.Fail("Không thể xử lý yêu cầu lúc này, vui lòng thử lại.");
            }
        }

        private static string? ValidateTarget(Booking booking, Showtime? target, DateTime now)
        {
            if (target == null) return "Suất chiếu muốn đổi sang không tồn tại.";
            if (target.MovieId != booking.Showtime.MovieId) return "Chỉ được đổi sang suất của cùng bộ phim.";
            if (target.ShowtimeId == booking.ShowtimeId) return "Bạn đang giữ vé của suất này rồi.";
            if (target.StartTime <= now.AddMinutes(MinMinutesBeforeNewShowtime)) return "Suất mới đã quá gần giờ chiếu hoặc đã chiếu.";
            return null;
        }

        /// <summary>
        /// Tự xếp ghế cùng loại còn trống ở suất mới. Giá vé mới không được cao hơn giá đã trả (chênh lệch thấp hơn không hoàn lại).
        /// Cùng phòng thì ưu tiên giữ nguyên số ghế cũ nếu còn trống.
        /// </summary>
        private async Task<(List<(BookingDetail Detail, Seat NewSeat)>? Plan, string? Error)> PlanExchangeAsync(Booking booking, Showtime target)
        {
            var now = DateTime.Now;
            var roomSeats = await _db.Seats.Where(s => s.RoomId == target.RoomId).ToListAsync();

            var taken = (await _db.BookingDetails.Occupying(now)
                .Where(d => d.Booking.ShowtimeId == target.ShowtimeId)
                .Select(d => d.SeatId).ToListAsync()).ToHashSet();
            var held = (await _db.SeatLocks
                .Where(l => l.ShowtimeId == target.ShowtimeId && l.LockStatus == LockStatuses.Locked && l.ExpiresAt > now)
                .Select(l => l.SeatId).ToListAsync()).ToHashSet();

            var free = roomSeats.Where(s => !taken.Contains(s.SeatId) && !held.Contains(s.SeatId))
                .OrderBy(s => s.RowNumber).ThenBy(s => s.SeatId).ToList();

            var oldSeatIds = booking.BookingDetails.Select(d => d.SeatId).ToHashSet();
            var used = new HashSet<int>();
            var plan = new List<(BookingDetail Detail, Seat NewSeat)>();

            foreach (var d in booking.BookingDetails.OrderBy(d => d.Seat.RowNumber).ThenBy(d => d.SeatId))
            {
                // Chỉ cho phép giữ ghế cũ của chính mình hoặc chuyển sang ghế không thuộc tập ghế cũ (tránh trùng khóa khi cập nhật)
                var pick = free.FirstOrDefault(s => s.SeatId == d.SeatId && !used.Contains(s.SeatId))
                    ?? free.FirstOrDefault(s => s.SeatType == d.Seat.SeatType && !used.Contains(s.SeatId) && !oldSeatIds.Contains(s.SeatId));
                if (pick == null || pick.SeatType != d.Seat.SeatType)
                    return (null, $"Suất mới không còn đủ ghế loại {d.Seat.SeatType} để đổi.");
                used.Add(pick.SeatId);
                plan.Add((d, pick));
            }

            var newTotal = plan.Sum(p => Pricing.SeatPrice(target.Price, p.NewSeat.SeatType));
            var oldTotal = booking.BookingDetails.Sum(d => d.Price);
            if (newTotal > oldTotal)
                return (null, $"Giá vé suất mới ({newTotal:N0} đ) cao hơn giá bạn đã trả ({oldTotal:N0} đ). Hãy chọn suất có giá bằng hoặc thấp hơn.");

            return (plan, null);
        }
    }
}
