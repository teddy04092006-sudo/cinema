namespace WebApplication10.Models;

/// <summary>Ca làm việc của nhân viên quầy: mở ca với tiền đầu ca, đóng ca để đối soát tiền mặt.</summary>
public partial class Shift
{
    public int ShiftId { get; set; }

    public int StaffId { get; set; }

    public DateTime OpenedAt { get; set; }

    public DateTime? ClosedAt { get; set; }

    public decimal OpeningCash { get; set; }

    public decimal CashSales { get; set; }

    public decimal TransferSales { get; set; }

    /// <summary>Tiền mặt lẽ ra phải có trong két = tiền đầu ca + doanh thu tiền mặt.</summary>
    public decimal ExpectedCash { get; set; }

    public decimal? CountedCash { get; set; }

    /// <summary>Chênh lệch = tiền đếm được - tiền lẽ ra phải có.</summary>
    public decimal? Difference { get; set; }

    public int OrderCount { get; set; }

    public int TicketCount { get; set; }

    /// <summary>Open hoặc Closed.</summary>
    public string Status { get; set; } = "Open";

    public string? Note { get; set; }

    public virtual User Staff { get; set; } = null!;

    public virtual ICollection<Booking> Bookings { get; set; } = new List<Booking>();
}
