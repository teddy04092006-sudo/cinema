using System;
using System.Collections.Generic;

namespace WebApplication10.Models;

public partial class User
{
    public int UserId { get; set; }

    public string FullName { get; set; } = null!;

    public string Email { get; set; } = null!;

    public string Password { get; set; } = null!;

    public string Phone { get; set; } = null!;

    public string Address { get; set; } = null!;

    public int RoleId { get; set; }

    /// <summary>false = tài khoản bị khóa, không đăng nhập được.</summary>
    public bool IsActive { get; set; } = true;

    /// <summary>Số dư Ví AOV (VNĐ). Nhận tiền hoàn khi trả vé và dùng để thanh toán đơn online. Không bao giờ âm.</summary>
    public decimal WalletBalance { get; set; }

    public virtual ICollection<Booking> Bookings { get; set; } = new List<Booking>();

    public virtual Role Role { get; set; } = null!;

    public virtual ICollection<SeatLock> SeatLocks { get; set; } = new List<SeatLock>();
}
