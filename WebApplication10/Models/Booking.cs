using System;
using System.Collections.Generic;

namespace WebApplication10.Models;

public partial class Booking
{
    public int BookingId { get; set; }

    public DateTime BookingDate { get; set; }

    public decimal TotalAmount { get; set; }

    public string BookingStatus { get; set; } = null!;

    public int UserId { get; set; }

    public int ShowtimeId { get; set; }

    public int? PromotionId { get; set; }

    /// <summary>"Online" hoặc "POS" (bán tại quầy).</summary>
    public string Channel { get; set; } = "Online";

    /// <summary>Hạn thanh toán của đơn đang chờ (Pending). Quá hạn thì bị dọn và nhả ghế.</summary>
    public DateTime? ExpiresAt { get; set; }

    /// <summary>Số tiền được giảm bởi mã khuyến mãi (chỉ áp dụng cho tiền vé).</summary>
    public decimal DiscountAmount { get; set; }

    /// <summary>Nhân viên bán (đơn POS).</summary>
    public int? StaffId { get; set; }

    /// <summary>Ca làm việc của đơn POS.</summary>
    public int? ShiftId { get; set; }

    /// <summary>Email nhận vé (đơn POS có thể nhập tay, đơn online dùng email tài khoản).</summary>
    public string? ContactEmail { get; set; }

    public virtual ICollection<BookingDetail> BookingDetails { get; set; } = new List<BookingDetail>();

    public virtual ICollection<OrderItem> OrderItems { get; set; } = new List<OrderItem>();

    public virtual ICollection<TicketChangeRequest> ChangeRequests { get; set; } = new List<TicketChangeRequest>();

    public virtual Payment? Payment { get; set; }

    public virtual User? Staff { get; set; }

    public virtual Shift? Shift { get; set; }

    public virtual Promotion? Promotion { get; set; }

    public virtual Showtime Showtime { get; set; } = null!;

    public virtual User User { get; set; } = null!;
}
