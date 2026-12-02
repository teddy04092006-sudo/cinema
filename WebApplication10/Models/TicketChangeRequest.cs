namespace WebApplication10.Models;

/// <summary>Yêu cầu đổi suất hoặc trả vé; chỉ có hiệu lực sau khi Manager duyệt.</summary>
public partial class TicketChangeRequest
{
    public int RequestId { get; set; }

    public int BookingId { get; set; }

    /// <summary>Refund (trả vé) hoặc Exchange (đổi suất).</summary>
    public string RequestType { get; set; } = "Refund";

    public string Reason { get; set; } = "";

    /// <summary>Suất chiếu muốn đổi sang (chỉ với Exchange).</summary>
    public int? NewShowtimeId { get; set; }

    /// <summary>Pending, Approved, Rejected, Cancelled.</summary>
    public string Status { get; set; } = "Pending";

    public int RequestedById { get; set; }

    public DateTime RequestedAt { get; set; }

    public int? ReviewedById { get; set; }

    public DateTime? ReviewedAt { get; set; }

    public string? ReviewNote { get; set; }

    public decimal? RefundAmount { get; set; }

    /// <summary>Hoàn về đâu: Wallet (Ví AOV của khách), Counter (đơn mua tại quầy, hoàn trực tiếp ở quầy) hoặc Manual (đơn hoàn trước khi có ví).</summary>
    public string? RefundMethod { get; set; }

    /// <summary>Mã giao dịch hoàn tiền (dạng HT...), dùng để đối chiếu với lịch sử ví và sổ doanh thu.</summary>
    public string? RefundTransactionCode { get; set; }

    /// <summary>Thời điểm tiền thực sự được hoàn.</summary>
    public DateTime? RefundedAt { get; set; }

    public virtual Booking Booking { get; set; } = null!;

    public virtual Showtime? NewShowtime { get; set; }

    public virtual User RequestedBy { get; set; } = null!;

    public virtual User? ReviewedBy { get; set; }
}
