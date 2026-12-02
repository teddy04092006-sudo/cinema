namespace WebApplication10.Models;

/// <summary>Món bán kèm: combo bắp nước, bắp, nước uống, snack.</summary>
public partial class FnbItem
{
    public int FnbItemId { get; set; }

    public string Name { get; set; } = null!;

    public string? Description { get; set; }

    /// <summary>Combo, Bắp, Nước, Snack.</summary>
    public string Category { get; set; } = "Combo";

    public decimal Price { get; set; }

    public bool IsActive { get; set; } = true;

    public virtual ICollection<OrderItem> OrderItems { get; set; } = new List<OrderItem>();
}
