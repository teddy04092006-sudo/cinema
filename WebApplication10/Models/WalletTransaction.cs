namespace WebApplication10.Models;

/// <summary>Một dòng lịch sử Ví AOV của khách: tiền hoàn vào ví (+) hoặc tiền trả cho đơn vé (−).</summary>
public partial class WalletTransaction
{
    public int WalletTransactionId { get; set; }

    public int UserId { get; set; }

    /// <summary>Số tiền biến động: dương là cộng vào ví, âm là trừ khỏi ví.</summary>
    public decimal Amount { get; set; }

    /// <summary>Refund (hoàn tiền vào ví) hoặc Payment (thanh toán đơn bằng ví).</summary>
    public string Type { get; set; } = "Refund";

    public int? BookingId { get; set; }

    /// <summary>Yêu cầu trả vé sinh ra khoản hoàn (chỉ với Type = Refund).</summary>
    public int? RequestId { get; set; }

    /// <summary>Số dư ví ngay sau giao dịch này.</summary>
    public decimal BalanceAfter { get; set; }

    public DateTime CreatedAt { get; set; }

    /// <summary>Mã giao dịch hiển thị cho khách, vd HT1A2B3C4D (hoàn) hoặc VI1A2B3C4D (thanh toán).</summary>
    public string Code { get; set; } = "";

    public string? Note { get; set; }

    public virtual User User { get; set; } = null!;

    public virtual Booking? Booking { get; set; }

    public virtual TicketChangeRequest? Request { get; set; }

}
