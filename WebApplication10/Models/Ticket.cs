using System;
using System.Collections.Generic;

namespace WebApplication10.Models;

public partial class Ticket
{
    public int TicketId { get; set; }

    public string TicketCode { get; set; } = null!;

    public string? Qrcode { get; set; }

    public DateTime IssuedDate { get; set; }

    public string TicketStatus { get; set; } = null!;

    public int BookingDetailId { get; set; }

    /// <summary>Thời điểm soát vé (vào rạp).</summary>
    public DateTime? UsedAt { get; set; }

    /// <summary>Người soát vé; null nếu soát bằng thiết bị dùng API key.</summary>
    public int? VerifiedByUserId { get; set; }

    public virtual BookingDetail BookingDetail { get; set; } = null!;
}
