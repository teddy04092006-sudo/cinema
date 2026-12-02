using System.Net;
using System.Net.Mail;
using System.Text;
using System.Threading.Channels;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using WebApplication10.Infrastructure;
using WebApplication10.Models;

namespace WebApplication10.Services
{
    /// <summary>Cấu hình SMTP trong mục Email của appsettings.json.</summary>
    public class EmailOptions
    {
        /// <summary>false: không gửi thật, chỉ lưu bản .html vào thư mục App_Data/emails để xem thử.</summary>
        public bool Enabled { get; set; }
        public string Host { get; set; } = "";
        public int Port { get; set; } = 587;
        public bool UseSsl { get; set; } = true;
        public string User { get; set; } = "";
        public string Password { get; set; } = "";
        public string FromAddress { get; set; } = "";
        public string FromName { get; set; } = "AOV Cinemas";
    }

    /// <summary>Hàng đợi trong bộ nhớ: thanh toán xong chỉ việc bỏ mã đơn vào đây, việc gửi mail chạy nền, không làm chậm khách.</summary>
    public class EmailQueue
    {
        private readonly Channel<int> _channel = Channel.CreateUnbounded<int>();

        public void Enqueue(int bookingId) => _channel.Writer.TryWrite(bookingId);

        public IAsyncEnumerable<int> ReadAllAsync(CancellationToken ct) => _channel.Reader.ReadAllAsync(ct);
    }

    public class TicketMailer
    {
        private readonly CinemaTicketContext _db;
        private readonly EmailOptions _options;
        private readonly IWebHostEnvironment _env;
        private readonly ILogger<TicketMailer> _logger;

        public TicketMailer(CinemaTicketContext db, IOptions<EmailOptions> options, IWebHostEnvironment env, ILogger<TicketMailer> logger)
        {
            _db = db;
            _options = options.Value;
            _env = env;
            _logger = logger;
        }

        public async Task SendBookingAsync(int bookingId, CancellationToken ct = default)
        {
            var booking = await _db.Bookings.AsNoTracking()
                .Include(b => b.User)
                .Include(b => b.Payment)
                .Include(b => b.OrderItems).ThenInclude(o => o.FnbItem)
                .Include(b => b.Showtime).ThenInclude(s => s.Movie)
                .Include(b => b.Showtime).ThenInclude(s => s.Room).ThenInclude(r => r.Cinema)
                .Include(b => b.BookingDetails).ThenInclude(d => d.Seat)
                .Include(b => b.BookingDetails).ThenInclude(d => d.Ticket)
                .AsSplitQuery()
                .FirstOrDefaultAsync(b => b.BookingId == bookingId, ct);
            if (booking == null || booking.BookingStatus != BookingStatuses.Completed) return;

            var to = !string.IsNullOrWhiteSpace(booking.ContactEmail) ? booking.ContactEmail! : booking.User.Email;
            if (string.IsNullOrWhiteSpace(to) || to.EndsWith("@pos.local", StringComparison.OrdinalIgnoreCase))
                return; // khách tại quầy không để lại email

            var tickets = booking.BookingDetails
                .Where(d => d.Ticket != null)
                .OrderBy(d => d.Seat.RowNumber).ThenBy(d => d.SeatId)
                .ToList();

            var subject = $"Vé xem phim {booking.Showtime.Movie.Title} - mã đơn #{booking.BookingId}";

            // Bản lưu thử khi chưa bật SMTP: ảnh QR nhúng thẳng dạng data URI
            if (!_options.Enabled || string.IsNullOrWhiteSpace(_options.Host))
            {
                var html = BuildHtml(booking, tickets, d => d.Ticket!.Qrcode ?? "");
                var dir = Path.Combine(_env.ContentRootPath, "App_Data", "emails");
                Directory.CreateDirectory(dir);
                var file = Path.Combine(dir, $"order-{booking.BookingId}-{DateTime.Now:yyyyMMddHHmmss}.html");
                await File.WriteAllTextAsync(file, $"<!-- To: {to} | Subject: {subject} -->\n" + html, Encoding.UTF8, ct);
                _logger.LogInformation("Email chưa bật SMTP, đã lưu bản thử tại {File}", file);
                return;
            }

            using var message = new MailMessage
            {
                From = new MailAddress(_options.FromAddress, _options.FromName),
                Subject = subject,
                SubjectEncoding = Encoding.UTF8,
                BodyEncoding = Encoding.UTF8,
                IsBodyHtml = true
            };
            message.To.Add(to);

            var cids = new Dictionary<int, string>();
            var htmlBody = BuildHtml(booking, tickets, d =>
            {
                var cid = "qr" + d.BookingDetailId;
                cids[d.BookingDetailId] = cid;
                return "cid:" + cid;
            });

            var view = AlternateView.CreateAlternateViewFromString(htmlBody, Encoding.UTF8, "text/html");
            foreach (var d in tickets)
            {
                var bytes = DecodeDataUri(d.Ticket!.Qrcode);
                if (bytes == null) continue;
                var res = new LinkedResource(new MemoryStream(bytes), "image/png") { ContentId = cids[d.BookingDetailId] };
                view.LinkedResources.Add(res);
            }
            message.AlternateViews.Add(view);

            using var smtp = new SmtpClient(_options.Host, _options.Port)
            {
                EnableSsl = _options.UseSsl,
                Credentials = string.IsNullOrEmpty(_options.User) ? null : new NetworkCredential(_options.User, _options.Password)
            };
            await smtp.SendMailAsync(message, ct);
            _logger.LogInformation("Đã gửi email vé của đơn {BookingId} tới {To}", booking.BookingId, to);
        }

        private static byte[]? DecodeDataUri(string? dataUri)
        {
            if (string.IsNullOrEmpty(dataUri)) return null;
            var i = dataUri.IndexOf("base64,", StringComparison.Ordinal);
            if (i < 0) return null;
            try { return Convert.FromBase64String(dataUri[(i + 7)..]); }
            catch (FormatException) { return null; }
        }

        private static string BuildHtml(Booking b, List<BookingDetail> tickets, Func<BookingDetail, string> qrSrc)
        {
            string E(string? s) => WebUtility.HtmlEncode(s ?? "");
            var st = b.Showtime;
            var sb = new StringBuilder();
            sb.Append("<div style=\"font-family:Arial,Helvetica,sans-serif;max-width:640px;margin:auto;color:#2a1d17\">");
            sb.Append("<h2 style=\"color:#a8141c;margin-bottom:4px\">AOV Cinemas - Vé xem phim của bạn</h2>");
            sb.Append($"<p>Cảm ơn bạn đã đặt vé. Mã đơn <b>#{b.BookingId}</b>, thanh toán lúc {b.BookingDate:HH:mm dd/MM/yyyy}.</p>");
            sb.Append("<table style=\"width:100%;border-collapse:collapse;margin:12px 0\">");
            void Row(string k, string v) => sb.Append($"<tr><td style=\"padding:4px 0;color:#7b6657;width:130px\">{E(k)}</td><td style=\"padding:4px 0\"><b>{E(v)}</b></td></tr>");
            Row("Phim", st.Movie.Title);
            Row("Rạp", st.Room.Cinema.CinemaName);
            Row("Phòng chiếu", $"{st.Room.RoomName} ({st.Room.RoomType})");
            Row("Suất chiếu", st.StartTime.ToString("HH:mm, dd/MM/yyyy"));
            sb.Append("</table>");

            foreach (var d in tickets)
            {
                sb.Append("<div style=\"border:1px solid #d9c8a8;border-radius:10px;padding:12px;margin-bottom:10px;background:#f4ead8\">");
                sb.Append("<table style=\"width:100%\"><tr><td>");
                sb.Append($"<div style=\"font-size:13px;color:#7b6657\">Ghế</div><div style=\"font-size:26px;font-weight:bold\">{E(d.Seat.SeatNumber)}</div>");
                sb.Append($"<div style=\"font-size:13px\">{E(d.Seat.SeatType)} - {d.Price:N0} đ</div>");
                sb.Append($"<div style=\"font-size:13px;margin-top:6px\">Mã vé: <b>{E(d.Ticket!.TicketCode)}</b></div>");
                sb.Append($"</td><td style=\"width:150px;text-align:right\"><img src=\"{qrSrc(d)}\" alt=\"QR\" width=\"140\" height=\"140\" /></td></tr></table>");
                sb.Append("</div>");
            }

            if (b.OrderItems.Count > 0)
            {
                sb.Append("<h3 style=\"margin-bottom:4px\">Bắp nước đã đặt</h3><ul style=\"margin-top:0\">");
                foreach (var o in b.OrderItems)
                    sb.Append($"<li>{o.Quantity} x {E(o.FnbItem.Name)} ({o.UnitPrice:N0} đ)</li>");
                sb.Append("</ul><p style=\"font-size:13px;color:#7b6657\">Nhận bắp nước tại quầy bằng cách đọc mã đơn.</p>");
            }

            sb.Append($"<p style=\"font-size:18px\">Tổng tiền: <b>{b.TotalAmount:N0} đ</b>");
            if (b.DiscountAmount > 0) sb.Append($" <span style=\"font-size:13px;color:#1e7a4a\">(đã giảm {b.DiscountAmount:N0} đ)</span>");
            sb.Append("</p>");
            sb.Append("<p style=\"font-size:13px;color:#7b6657\">Đưa mã QR của từng ghế cho nhân viên soát vé. Có thể vào rạp sớm nhất ");
            sb.Append($"{Pricing.EntryEarlyMinutes} phút trước giờ chiếu. Đổi hoặc trả vé cần gửi yêu cầu trước giờ chiếu ít nhất {Pricing.CancelBeforeHours} tiếng và được quản lý duyệt.</p>");
            sb.Append("</div>");
            return sb.ToString();
        }
    }

    /// <summary>Đọc hàng đợi và gửi email vé. Lỗi gửi mail chỉ được ghi log, không ảnh hưởng đơn hàng.</summary>
    public class EmailWorker : BackgroundService
    {
        private readonly EmailQueue _queue;
        private readonly IServiceScopeFactory _scopes;
        private readonly ILogger<EmailWorker> _logger;

        public EmailWorker(EmailQueue queue, IServiceScopeFactory scopes, ILogger<EmailWorker> logger)
        {
            _queue = queue;
            _scopes = scopes;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            try
            {
                await foreach (var bookingId in _queue.ReadAllAsync(stoppingToken))
                {
                    try
                    {
                        using var scope = _scopes.CreateScope();
                        var mailer = scope.ServiceProvider.GetRequiredService<TicketMailer>();
                        await mailer.SendBookingAsync(bookingId, stoppingToken);
                    }
                    catch (Exception ex) when (ex is not OperationCanceledException)
                    {
                        _logger.LogError(ex, "Không gửi được email vé của đơn {BookingId}", bookingId);
                    }
                }
            }
            catch (OperationCanceledException)
            {
                // ứng dụng đang tắt
            }
        }
    }

    /// <summary>Mỗi 30 giây: hết hạn khóa ghế quá 5 phút và hủy đơn chờ thanh toán quá hạn.</summary>
    public class PendingOrderCleaner : BackgroundService
    {
        private readonly IServiceScopeFactory _scopes;
        private readonly ILogger<PendingOrderCleaner> _logger;

        public PendingOrderCleaner(IServiceScopeFactory scopes, ILogger<PendingOrderCleaner> logger)
        {
            _scopes = scopes;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    using var scope = _scopes.CreateScope();
                    var orders = scope.ServiceProvider.GetRequiredService<OrderService>();
                    var (locks, expired) = await orders.ExpireStaleAsync();
                    if (locks > 0 || expired > 0)
                        _logger.LogInformation("Đã dọn {Locks} khóa ghế và {Orders} đơn quá hạn", locks, expired);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    _logger.LogError(ex, "Lỗi khi dọn đơn hết hạn");
                }

                try { await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken); }
                catch (OperationCanceledException) { break; }
            }
        }
    }
}
