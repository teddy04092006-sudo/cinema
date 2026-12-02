using Microsoft.EntityFrameworkCore;
using WebApplication10.Infrastructure;
using WebApplication10.Models;

namespace WebApplication10.Services
{
    public class TicketInfo
    {
        public string TicketCode { get; set; } = "";
        public string Movie { get; set; } = "";
        public string Cinema { get; set; } = "";
        public string Room { get; set; } = "";
        public string Seat { get; set; } = "";
        public DateTime StartTime { get; set; }
        public DateTime EndTime { get; set; }
        public string Status { get; set; } = "";
        public DateTime? UsedAt { get; set; }
    }

    public class VerifyResult
    {
        public bool Valid { get; set; }

        /// <summary>OK, NOT_FOUND, CANCELLED, ALREADY_USED, TOO_EARLY, EXPIRED, INVALID_REQUEST.</summary>
        public string Code { get; set; } = "";
        public string Message { get; set; } = "";
        public int HttpStatus { get; set; } = 200;
        public TicketInfo? Ticket { get; set; }
    }

    /// <summary>Soát vé: đổi trạng thái Valid sang Used bằng MỘT câu lệnh UPDATE có điều kiện, nên hai máy quét cùng quét một vé thì chỉ một máy thành công.</summary>
    public class TicketVerifier
    {
        private readonly CinemaTicketContext _db;

        public TicketVerifier(CinemaTicketContext db)
        {
            _db = db;
        }

        public async Task<VerifyResult> VerifyAsync(string? rawCode, int? verifierUserId)
        {
            var code = rawCode?.Trim().ToUpperInvariant();
            if (string.IsNullOrEmpty(code))
                return new VerifyResult { Code = "INVALID_REQUEST", Message = "Vui lòng nhập mã vé.", HttpStatus = 400 };

            var row = await _db.Tickets.AsNoTracking()
                .Where(t => t.TicketCode == code)
                .Select(t => new
                {
                    t.TicketId,
                    t.TicketStatus,
                    t.UsedAt,
                    BookingStatus = t.BookingDetail.Booking.BookingStatus,
                    Seat = t.BookingDetail.Seat.SeatNumber,
                    Movie = t.BookingDetail.Booking.Showtime.Movie.Title,
                    Start = t.BookingDetail.Booking.Showtime.StartTime,
                    End = t.BookingDetail.Booking.Showtime.EndTime,
                    Room = t.BookingDetail.Booking.Showtime.Room.RoomName,
                    Cinema = t.BookingDetail.Booking.Showtime.Room.Cinema.CinemaName
                })
                .FirstOrDefaultAsync();

            if (row == null)
                return new VerifyResult { Code = "NOT_FOUND", Message = "Không tìm thấy vé có mã " + code + ".", HttpStatus = 404 };

            var info = new TicketInfo
            {
                TicketCode = code,
                Movie = row.Movie,
                Cinema = row.Cinema,
                Room = row.Room,
                Seat = row.Seat,
                StartTime = row.Start,
                EndTime = row.End,
                Status = row.TicketStatus,
                UsedAt = row.UsedAt
            };

            VerifyResult Reject(string c, string msg) => new() { Code = c, Message = msg, HttpStatus = 409, Ticket = info };

            if (row.TicketStatus == TicketStatuses.Cancelled || row.BookingStatus != BookingStatuses.Completed)
                return Reject("CANCELLED", "Vé đã bị hủy hoặc đã được hoàn tiền, không thể vào rạp.");
            if (row.TicketStatus == TicketStatuses.Used)
                return Reject("ALREADY_USED", "Vé đã được sử dụng" + (row.UsedAt != null ? " lúc " + row.UsedAt.Value.ToString("HH:mm dd/MM/yyyy") : "") + ".");

            var now = DateTime.Now;
            if (now < row.Start.AddMinutes(-Pricing.EntryEarlyMinutes))
                return Reject("TOO_EARLY", "Chưa đến giờ vào rạp. Suất chiếu bắt đầu lúc " + row.Start.ToString("HH:mm dd/MM/yyyy") + ".");
            if (now > row.End)
                return Reject("EXPIRED", "Suất chiếu đã kết thúc lúc " + row.End.ToString("HH:mm dd/MM/yyyy") + ".");

            int? verifier = verifierUserId;
            var updated = await _db.Tickets
                .Where(t => t.TicketId == row.TicketId && t.TicketStatus == TicketStatuses.Valid)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(t => t.TicketStatus, TicketStatuses.Used)
                    .SetProperty(t => t.UsedAt, (DateTime?)now)
                    .SetProperty(t => t.VerifiedByUserId, verifier));
            if (updated == 0)
                return Reject("ALREADY_USED", "Vé vừa được máy quét khác xác nhận.");

            info.Status = TicketStatuses.Used;
            info.UsedAt = now;
            return new VerifyResult
            {
                Valid = true,
                Code = "OK",
                Message = "Soát vé thành công: ghế " + row.Seat + ", phim " + row.Movie + ".",
                Ticket = info
            };
        }
    }
}
