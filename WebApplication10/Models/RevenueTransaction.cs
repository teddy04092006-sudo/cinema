namespace WebApplication10.Models;

/// <summary>
/// Sổ doanh thu: mỗi lần BÁN (đơn chuyển sang Completed) ghi một dòng Sale mang số dương,
/// mỗi lần HOÀN TIỀN ghi một dòng Refund mang số âm. Báo cáo cộng sổ này theo ngày giao dịch (CreatedAt).
/// </summary>
public partial class RevenueTransaction
{
    public int RevenueTransactionId { get; set; }

    /// <summary>Sale hoặc Refund.</summary>
    public string Type { get; set; } = "Sale";

    /// <summary>Sale: số dương. Refund: số âm.</summary>
    public decimal Amount { get; set; }

    public int BookingId { get; set; }

    /// <summary>Ca làm việc của đơn POS (null với đơn online).</summary>
    public int? ShiftId { get; set; }

    /// <summary>Online hoặc POS.</summary>
    public string Channel { get; set; } = "Online";

    /// <summary>Tên phương thức thanh toán của đơn (QR, tiền mặt, Ví AOV).</summary>
    public string PaymentMethod { get; set; } = "";

    /// <summary>Thời điểm giao dịch thực tế (lúc xác nhận tiền / lúc duyệt hoàn), không phải ngày đặt vé.</summary>
    public DateTime CreatedAt { get; set; }

    /// <summary>Người thực hiện: nhân viên xác nhận/bán, quản lý duyệt hoàn, hoặc khách (thanh toán bằng ví).</summary>
    public int? CreatedByUserId { get; set; }

    public string? Note { get; set; }

    public virtual Booking Booking { get; set; } = null!;

    public virtual Shift? Shift { get; set; }

    public virtual User? CreatedBy { get; set; }
}
