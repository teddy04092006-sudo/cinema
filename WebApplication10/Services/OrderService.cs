using System.Data;
using Microsoft.EntityFrameworkCore;
using WebApplication10.Infrastructure;
using WebApplication10.Models;

namespace WebApplication10.Services
{
    public class OrderRequest
    {
        public int ShowtimeId { get; set; }

        /// <summary>Người sở hữu các khóa ghế (khách online, hoặc nhân viên với đơn POS).</summary>
        public int LockOwnerId { get; set; }

        /// <summary>Người được ghi nhận là chủ đơn (khách online, hoặc tài khoản "khách tại quầy" với đơn POS).</summary>
        public int BuyerId { get; set; }

        public string PaymentMethodKey { get; set; } = PayMethods.QrKey;
        public string? PromoCode { get; set; }
        public Dictionary<int, int>? Fnb { get; set; }
        public string Channel { get; set; } = Channels.Online;
        public int? StaffId { get; set; }
        public int? ShiftId { get; set; }
        public string? ContactEmail { get; set; }
    }

    public class OrderResult
    {
        public bool Ok { get; set; }
        public string? Error { get; set; }

        /// <summary>true nếu lỗi do hết hạn giữ ghế / ghế bị mất: nên đưa khách về sơ đồ ghế.</summary>
        public bool BackToSeats { get; set; }
        public Booking? Booking { get; set; }

        public static OrderResult Fail(string error, bool backToSeats = false) => new() { Error = error, BackToSeats = backToSeats };
    }

    public class OrderQuote
    {
        public List<SeatLine> Lines { get; set; } = new();
        public decimal TicketSubtotal { get; set; }
        public decimal Discount { get; set; }
        public decimal FnbTotal { get; set; }
        public decimal Total => TicketSubtotal - Discount + FnbTotal;
        public Promotion? Promotion { get; set; }
        public string? PromoError { get; set; }
        public DateTime? ExpiresAt { get; set; }
    }

    /// <summary>Toàn bộ nghiệp vụ đơn hàng: báo giá, tạo đơn, xác nhận thanh toán, hủy, dọn đơn hết hạn.</summary>
    public class OrderService
    {
        private readonly CinemaTicketContext _db;
        private readonly SeatLockService _locks;
        private readonly EmailQueue _emailQueue;
        private readonly ILogger<OrderService> _logger;

        public OrderService(CinemaTicketContext db, SeatLockService locks, EmailQueue emailQueue, ILogger<OrderService> logger)
        {
            _db = db;
            _locks = locks;
            _emailQueue = emailQueue;
            _logger = logger;
        }

        // ---------- Báo giá ----------

        public async Task<OrderQuote?> QuoteAsync(int showtimeId, int lockOwnerId, string? promoCode, IDictionary<int, int>? fnb)
        {
            var locks = await _locks.ActiveLocksAsync(showtimeId, lockOwnerId);
            if (locks.Count == 0) return null;

            var showtime = await _db.Showtimes.AsNoTracking().FirstAsync(s => s.ShowtimeId == showtimeId);
            var quote = new OrderQuote
            {
                Lines = locks.OrderBy(l => l.Seat.RowNumber).ThenBy(l => l.SeatId)
                    .Select(l => new SeatLine { Seat = l.Seat, Price = Pricing.SeatPrice(showtime.Price, l.Seat.SeatType) })
                    .ToList(),
                ExpiresAt = locks.Min(l => l.ExpiresAt)
            };
            quote.TicketSubtotal = quote.Lines.Sum(x => x.Price);

            if (!string.IsNullOrWhiteSpace(promoCode))
            {
                var promo = await FindPromotionAsync(promoCode);
                if (promo == null) quote.PromoError = "Mã không hợp lệ, đã hết hạn hoặc hết lượt.";
                else
                {
                    quote.Promotion = promo;
                    quote.Discount = Pricing.Discount(quote.TicketSubtotal, promo);
                }
            }

            var (fnbLines, _) = await ResolveFnbAsync(fnb);
            quote.FnbTotal = fnbLines.Sum(x => x.Quantity * x.UnitPrice);
            return quote;
        }

        // ---------- Tạo đơn ----------

        public async Task<OrderResult> CreateOrderAsync(OrderRequest req)
        {
            var methodName = PayMethods.NameOf(req.PaymentMethodKey);
            if (methodName == null) return OrderResult.Fail("Vui lòng chọn phương thức thanh toán!");
            if (req.PaymentMethodKey == PayMethods.CashKey && req.Channel != Channels.Pos)
                return OrderResult.Fail("Thanh toán tiền mặt chỉ áp dụng khi mua tại quầy.");
            if (req.PaymentMethodKey == PayMethods.WalletKey && req.Channel != Channels.Online)
                return OrderResult.Fail("Ví AOV chỉ dùng để thanh toán khi đặt vé online.");
            var isWallet = req.PaymentMethodKey == PayMethods.WalletKey;

            await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            try
            {
                var now = DateTime.Now;

                var locks = await _db.SeatLocks.Include(l => l.Seat)
                    .Where(l => l.ShowtimeId == req.ShowtimeId && l.UserId == req.LockOwnerId
                        && l.LockStatus == LockStatuses.Locked && l.ExpiresAt > now)
                    .ToListAsync();
                if (locks.Count == 0)
                    return OrderResult.Fail("Thời gian giữ ghế đã hết. Vui lòng chọn ghế lại!", backToSeats: true);

                var showtime = await _db.Showtimes.FirstOrDefaultAsync(s => s.ShowtimeId == req.ShowtimeId);
                if (showtime == null) return OrderResult.Fail("Suất chiếu không tồn tại.");
                if (showtime.StartTime <= now) return OrderResult.Fail("Suất chiếu này đã bắt đầu!");

                var seatIds = locks.Select(l => l.SeatId).ToList();
                var conflict = await _db.BookingDetails.Occupying(now)
                    .AnyAsync(d => d.Booking.ShowtimeId == req.ShowtimeId && seatIds.Contains(d.SeatId));
                if (conflict)
                    return OrderResult.Fail("Một số ghế đã có người đặt. Vui lòng chọn lại!", backToSeats: true);

                var prices = locks.ToDictionary(l => l.SeatId, l => Pricing.SeatPrice(showtime.Price, l.Seat.SeatType));
                var ticketSubtotal = prices.Values.Sum();

                // F&B: giá luôn lấy từ CSDL, không tin dữ liệu khách gửi lên
                var (fnbLines, fnbError) = await ResolveFnbAsync(req.Fnb);
                if (fnbError != null) return OrderResult.Fail(fnbError);
                var fnbTotal = fnbLines.Sum(x => x.Quantity * x.UnitPrice);

                decimal discount = 0;
                int? promotionId = null;
                if (!string.IsNullOrWhiteSpace(req.PromoCode))
                {
                    var promo = await FindPromotionAsync(req.PromoCode);
                    if (promo == null) return OrderResult.Fail("Mã khuyến mãi không hợp lệ hoặc đã hết hạn!");
                    discount = Pricing.Discount(ticketSubtotal, promo);
                    promotionId = promo.PromotionId;
                    promo.Quantity -= 1;
                }

                var total = ticketSubtotal - discount + fnbTotal;

                // Đơn 0 đồng (mã giảm 100% và không mua F&B) thì không cần chuyển khoản.
                // Thanh toán bằng ví hoàn tất ngay (trừ tiền trong ví), không cần nhân viên xác nhận.
                var completeNow = req.PaymentMethodKey == PayMethods.CashKey || isWallet || total <= 0;

                // Trừ ví bằng một câu UPDATE có điều kiện (số dư >= tổng tiền): hai đơn cùng lúc không thể làm ví âm
                decimal walletBalanceAfter = 0;
                if (isWallet && total > 0)
                {
                    var debited = await _db.Users.Where(u => u.UserId == req.BuyerId && u.WalletBalance >= total)
                        .ExecuteUpdateAsync(s => s.SetProperty(u => u.WalletBalance, u => u.WalletBalance - total));
                    if (debited == 0)
                    {
                        var have = await _db.Users.AsNoTracking().Where(u => u.UserId == req.BuyerId)
                            .Select(u => u.WalletBalance).FirstOrDefaultAsync();
                        return OrderResult.Fail($"Số dư Ví AOV không đủ (còn {have:N0} đ, cần {total:N0} đ). Hãy chọn phương thức khác.");
                    }
                    walletBalanceAfter = await _db.Users.AsNoTracking().Where(u => u.UserId == req.BuyerId)
                        .Select(u => u.WalletBalance).FirstAsync();
                }

                var booking = new Booking
                {
                    BookingDate = now,
                    TotalAmount = total,
                    DiscountAmount = discount,
                    BookingStatus = completeNow ? BookingStatuses.Completed : BookingStatuses.Pending,
                    ExpiresAt = completeNow ? null : now.AddMinutes(Pricing.PaymentMinutes),
                    UserId = req.BuyerId,
                    ShowtimeId = req.ShowtimeId,
                    PromotionId = promotionId,
                    Channel = req.Channel,
                    StaffId = req.StaffId,
                    ShiftId = req.ShiftId,
                    ContactEmail = string.IsNullOrWhiteSpace(req.ContactEmail) ? null : req.ContactEmail.Trim()
                };

                foreach (var l in locks.OrderBy(l => l.Seat.RowNumber).ThenBy(l => l.SeatId))
                {
                    booking.BookingDetails.Add(new BookingDetail
                    {
                        SeatId = l.SeatId,
                        Price = prices[l.SeatId],
                        Ticket = completeNow ? TicketFactory.NewTicket(now) : null   // vé QR chỉ phát hành sau khi xác nhận thanh toán
                    });
                    l.LockStatus = LockStatuses.Consumed;
                }

                foreach (var f in fnbLines)
                    booking.OrderItems.Add(new OrderItem { FnbItemId = f.FnbItemId, Quantity = f.Quantity, UnitPrice = f.UnitPrice });

                booking.Payment = new Payment
                {
                    PaymentMethod = methodName,
                    Amount = total,
                    PaymentDate = now,
                    PaymentStatus = completeNow ? PaymentStatuses.Success : PaymentStatuses.Pending,
                    TransactionCode = req.PaymentMethodKey == PayMethods.CashKey
                        ? "TM" + Guid.NewGuid().ToString("N")[..10].ToUpperInvariant()
                        : isWallet
                            ? "VI" + Guid.NewGuid().ToString("N")[..10].ToUpperInvariant()
                            : "VE" + Guid.NewGuid().ToString("N")[..8].ToUpperInvariant()   // dùng làm nội dung chuyển khoản
                };

                _db.Bookings.Add(booking);

                if (isWallet && total > 0)
                {
                    _db.WalletTransactions.Add(new WalletTransaction
                    {
                        UserId = req.BuyerId,
                        Amount = -total,
                        Type = WalletTypes.Payment,
                        Booking = booking,
                        BalanceAfter = walletBalanceAfter,
                        CreatedAt = now,
                        Code = booking.Payment.TransactionCode,
                        Note = "Thanh toán đơn vé bằng Ví AOV"
                    });
                }

                // Ghi sổ doanh thu đúng lúc đơn chuyển sang Completed (tiền mặt POS, ví, đơn 0 đồng không ghi)
                if (completeNow) Ledger.RecordSale(_db, booking, methodName, now, req.StaffId ?? req.LockOwnerId);

                await _db.SaveChangesAsync();
                await tx.CommitAsync();

                if (completeNow) _emailQueue.Enqueue(booking.BookingId);
                return new OrderResult { Ok = true, Booking = booking };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi khi tạo đơn cho suất chiếu {ShowtimeId}", req.ShowtimeId);
                return OrderResult.Fail("Có lỗi xảy ra trong quá trình đặt vé, vui lòng thử lại!", backToSeats: true);
            }
        }

        // ---------- Khách báo đã chuyển khoản ----------

        /// <summary>
        /// Khách bấm "Tôi đã chuyển khoản". Việc này KHÔNG phát hành vé: đơn chuyển sang trạng thái thanh toán
        /// "Submitted" (chờ nhân viên/quản lý đối chiếu sao kê) và được giữ ghế thêm tối thiểu <see cref="Pricing.ReviewMinutes"/> phút.
        /// </summary>
        public async Task<OrderResult> SubmitTransferAsync(int bookingId)
        {
            var booking = await _db.Bookings.Include(b => b.Payment).FirstOrDefaultAsync(b => b.BookingId == bookingId);
            if (booking == null || booking.Payment == null) return OrderResult.Fail("Không tìm thấy đơn.");
            if (booking.BookingStatus == BookingStatuses.Completed) return new OrderResult { Ok = true, Booking = booking };

            var now = DateTime.Now;
            if (booking.BookingStatus != BookingStatuses.Pending || booking.ExpiresAt == null || booking.ExpiresAt <= now)
                return OrderResult.Fail("Đơn thanh toán đã hết hạn hoặc không còn hiệu lực.");

            if (booking.Payment.PaymentStatus == PaymentStatuses.Submitted)
                return new OrderResult { Ok = true, Booking = booking };

            booking.Payment.PaymentStatus = PaymentStatuses.Submitted;
            booking.Payment.PaymentDate = now;
            var holdUntil = now.AddMinutes(Pricing.ReviewMinutes);
            if (booking.ExpiresAt < holdUntil) booking.ExpiresAt = holdUntil;

            await _db.SaveChangesAsync();
            return new OrderResult { Ok = true, Booking = booking };
        }

        /// <summary>Nhân viên đối chiếu nhưng chưa thấy tiền: đưa đơn về "chưa chuyển khoản" để khách chuyển lại, ghế vẫn được giữ.</summary>
        public async Task<OrderResult> RejectTransferAsync(int bookingId)
        {
            var booking = await _db.Bookings.Include(b => b.Payment).FirstOrDefaultAsync(b => b.BookingId == bookingId);
            if (booking == null || booking.Payment == null) return OrderResult.Fail("Không tìm thấy đơn.");
            if (booking.BookingStatus != BookingStatuses.Pending) return OrderResult.Fail("Đơn không còn ở trạng thái chờ thanh toán.");

            var now = DateTime.Now;
            booking.Payment.PaymentStatus = PaymentStatuses.Pending;
            var retryUntil = now.AddMinutes(Pricing.PaymentMinutes);
            if (booking.ExpiresAt == null || booking.ExpiresAt < retryUntil) booking.ExpiresAt = retryUntil;

            await _db.SaveChangesAsync();
            return new OrderResult { Ok = true, Booking = booking };
        }

        // ---------- Xác nhận thanh toán ----------

        /// <summary>
        /// Nhân viên/quản lý xác nhận đã nhận tiền: chuyển đơn sang Completed và phát hành vé. Gọi nhiều lần vẫn an toàn.
        /// Đây là cách DUY NHẤT để đơn QR có vé (khách không tự xác nhận được).
        /// </summary>
        public async Task<OrderResult> ConfirmPaymentAsync(int bookingId, int? confirmedByUserId = null)
        {
            var booking = await _db.Bookings
                .Include(b => b.Payment)
                .Include(b => b.BookingDetails).ThenInclude(d => d.Ticket)
                .FirstOrDefaultAsync(b => b.BookingId == bookingId);
            if (booking == null || booking.Payment == null) return OrderResult.Fail("Không tìm thấy đơn.");
            if (booking.BookingStatus == BookingStatuses.Completed) return new OrderResult { Ok = true, Booking = booking };

            var now = DateTime.Now;
            if (booking.BookingStatus != BookingStatuses.Pending || booking.ExpiresAt == null || booking.ExpiresAt <= now)
                return OrderResult.Fail("Đơn thanh toán đã hết hạn hoặc không còn hiệu lực.");

            foreach (var d in booking.BookingDetails.Where(d => d.Ticket == null))
                d.Ticket = TicketFactory.NewTicket(now);

            booking.BookingStatus = BookingStatuses.Completed;
            booking.ExpiresAt = null;
            booking.Payment.PaymentStatus = PaymentStatuses.Success;
            booking.Payment.PaymentDate = now;

            // Ghi sổ doanh thu cùng lúc xác nhận tiền (cùng một lần lưu)
            Ledger.RecordSale(_db, booking, booking.Payment.PaymentMethod, now, confirmedByUserId);

            try
            {
                await _db.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                // Hai người cùng xác nhận một đơn: chỉ mục duy nhất của sổ doanh thu chặn dòng thứ hai, đơn đã được người kia xác nhận
                _db.ChangeTracker.Clear();
                var again = await _db.Bookings.AsNoTracking().FirstOrDefaultAsync(b => b.BookingId == bookingId);
                if (again?.BookingStatus == BookingStatuses.Completed) return new OrderResult { Ok = true, Booking = again };
                throw;
            }
            _logger.LogInformation("Đơn {BookingId} được người dùng {UserId} xác nhận đã nhận {Amount} đ", booking.BookingId, confirmedByUserId, booking.TotalAmount);
            _emailQueue.Enqueue(booking.BookingId);
            return new OrderResult { Ok = true, Booking = booking };
        }

        // ---------- Hủy đơn chưa thanh toán ----------

        public async Task<OrderResult> CancelPendingAsync(int bookingId)
        {
            var booking = await _db.Bookings.Include(b => b.Payment).FirstOrDefaultAsync(b => b.BookingId == bookingId);
            if (booking == null) return OrderResult.Fail("Không tìm thấy đơn.");
            if (booking.BookingStatus != BookingStatuses.Pending) return OrderResult.Fail("Chỉ hủy được đơn đang chờ thanh toán.");

            booking.BookingStatus = BookingStatuses.Cancelled;
            booking.ExpiresAt = null;
            if (booking.Payment != null) booking.Payment.PaymentStatus = PaymentStatuses.Failed;
            if (booking.PromotionId != null)
                await _db.Promotions.Where(p => p.PromotionId == booking.PromotionId)
                    .ExecuteUpdateAsync(s => s.SetProperty(p => p.Quantity, p => p.Quantity + 1));
            await _db.SaveChangesAsync();
            return new OrderResult { Ok = true, Booking = booking };
        }

        // ---------- Dọn dẹp ----------

        /// <summary>
        /// Đánh dấu hết hạn các khóa ghế quá 5 phút và hủy các đơn chờ thanh toán quá hạn (nhả ghế, trả lại lượt khuyến mãi).
        /// Được gọi định kỳ bởi PendingOrderCleaner; có thể gọi thêm bất cứ lúc nào vì an toàn khi chạy lặp.
        /// </summary>
        public async Task<(int locks, int orders)> ExpireStaleAsync()
        {
            var now = DateTime.Now;

            var lockCount = await _db.SeatLocks
                .Where(l => l.LockStatus == LockStatuses.Locked && l.ExpiresAt <= now)
                .ExecuteUpdateAsync(s => s.SetProperty(l => l.LockStatus, LockStatuses.Expired));

            var stale = await _db.Bookings.Include(b => b.Payment)
                .Where(b => b.BookingStatus == BookingStatuses.Pending && (b.ExpiresAt == null || b.ExpiresAt <= now))
                .ToListAsync();
            if (stale.Count == 0) return (lockCount, 0);

            await using var tx = await _db.Database.BeginTransactionAsync();
            foreach (var b in stale)
            {
                b.BookingStatus = BookingStatuses.Expired;
                if (b.Payment != null) b.Payment.PaymentStatus = PaymentStatuses.Failed;
            }
            await _db.SaveChangesAsync();

            foreach (var g in stale.Where(b => b.PromotionId != null).GroupBy(b => b.PromotionId!.Value))
            {
                var promoId = g.Key;
                var n = g.Count();
                await _db.Promotions.Where(p => p.PromotionId == promoId)
                    .ExecuteUpdateAsync(s => s.SetProperty(p => p.Quantity, p => p.Quantity + n));
            }
            await tx.CommitAsync();
            return (lockCount, stale.Count);
        }

        // ---------- Hàm dùng chung ----------

        public async Task<Promotion?> FindPromotionAsync(string? code)
        {
            if (string.IsNullOrWhiteSpace(code)) return null;
            var c = code.Trim();
            var today = DateOnly.FromDateTime(DateTime.Today);
            return await _db.Promotions.FirstOrDefaultAsync(p => p.PromotionCode == c && p.Status == "Active"
                && p.StartDate <= today && p.EndDate >= today && p.Quantity > 0);
        }

        private sealed record FnbLine(int FnbItemId, int Quantity, decimal UnitPrice);

        private async Task<(List<FnbLine> lines, string? error)> ResolveFnbAsync(IDictionary<int, int>? requested)
        {
            var lines = new List<FnbLine>();
            if (requested == null) return (lines, null);

            var wanted = requested.Where(kv => kv.Value > 0).ToDictionary(kv => kv.Key, kv => kv.Value);
            if (wanted.Count == 0) return (lines, null);

            var ids = wanted.Keys.ToList();
            var items = await _db.FnbItems.AsNoTracking().Where(f => ids.Contains(f.FnbItemId) && f.IsActive).ToListAsync();
            if (items.Count != ids.Count) return (lines, "Có món F&B không còn được bán. Vui lòng chọn lại.");

            foreach (var item in items)
            {
                var qty = wanted[item.FnbItemId];
                if (qty > Pricing.MaxFnbPerItem) return (lines, $"Mỗi món chỉ mua tối đa {Pricing.MaxFnbPerItem} phần.");
                lines.Add(new FnbLine(item.FnbItemId, qty, item.Price));
            }
            return (lines, null);
        }
    }
}
