namespace WebApplication10.Models;

/// <summary>Một dòng F&amp;B trong đơn; UnitPrice là giá tại thời điểm mua.</summary>
public partial class OrderItem
{
    public int OrderItemId { get; set; }

    public int BookingId { get; set; }

    public int FnbItemId { get; set; }

    public int Quantity { get; set; }

    public decimal UnitPrice { get; set; }

    public virtual Booking Booking { get; set; } = null!;

    public virtual FnbItem FnbItem { get; set; } = null!;
}
