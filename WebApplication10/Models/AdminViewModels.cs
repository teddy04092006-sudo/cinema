using System.ComponentModel.DataAnnotations;

namespace WebApplication10.Models;

public class MovieForm
{
    public int MovieId { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập tên phim")]
    [StringLength(200, ErrorMessage = "Tên phim tối đa 200 ký tự")]
    public string Title { get; set; } = "";

    public string? Description { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập thể loại")]
    [StringLength(100, ErrorMessage = "Thể loại tối đa 100 ký tự")]
    public string Genre { get; set; } = "";

    [StringLength(255, ErrorMessage = "Đường dẫn poster tối đa 255 ký tự")]
    public string? Poster { get; set; }

    /// <summary>Ảnh poster tải lên trực tiếp từ trang web (JPG, PNG, WEBP, GIF; tối đa 5 MB).</summary>
    public IFormFile? PosterFile { get; set; }

    [Required(ErrorMessage = "Vui lòng chọn ngày phát hành")]
    public DateOnly? ReleaseDate { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập ngôn ngữ")]
    [StringLength(50, ErrorMessage = "Ngôn ngữ tối đa 50 ký tự")]
    public string Language { get; set; } = "Phụ đề tiếng Việt";

    [Required(ErrorMessage = "Vui lòng nhập độ tuổi")]
    [StringLength(20, ErrorMessage = "Độ tuổi tối đa 20 ký tự")]
    public string AgeRating { get; set; } = "T13";

    [Range(30, 400, ErrorMessage = "Thời lượng từ 30 đến 400 phút")]
    public int DurationMinutes { get; set; } = 120;

    [StringLength(100, ErrorMessage = "Đạo diễn tối đa 100 ký tự")]
    public string? Director { get; set; }

    [StringLength(300, ErrorMessage = "Diễn viên tối đa 300 ký tự")]
    public string? Cast { get; set; }

    [StringLength(300, ErrorMessage = "Link trailer tối đa 300 ký tự")]
    public string? TrailerUrl { get; set; }

    public bool IsActive { get; set; } = true;
}

public class ShowtimeForm
{
    public int ShowtimeId { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Vui lòng chọn phim")]
    public int MovieId { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Vui lòng chọn phòng chiếu")]
    public int RoomId { get; set; }

    [Required(ErrorMessage = "Vui lòng chọn giờ chiếu")]
    public DateTime? StartTime { get; set; }

    [Range(1000, 10000000, ErrorMessage = "Giá vé cơ bản không hợp lệ")]
    public decimal Price { get; set; } = 90000;
}

public class PromotionForm
{
    public int PromotionId { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập mã")]
    [StringLength(50, MinimumLength = 3, ErrorMessage = "Mã từ 3 đến 50 ký tự")]
    [RegularExpression(@"^[A-Za-z0-9_-]+$", ErrorMessage = "Mã chỉ gồm chữ, số, gạch ngang, gạch dưới")]
    public string PromotionCode { get; set; } = "";

    [Required]
    public string DiscountType { get; set; } = "Percentage";

    [Range(1, 100000000, ErrorMessage = "Giá trị giảm không hợp lệ")]
    public decimal DiscountValue { get; set; }

    [Required(ErrorMessage = "Vui lòng chọn ngày bắt đầu")]
    public DateOnly? StartDate { get; set; }

    [Required(ErrorMessage = "Vui lòng chọn ngày kết thúc")]
    public DateOnly? EndDate { get; set; }

    [Range(0, 1000000, ErrorMessage = "Số lượt không hợp lệ")]
    public int Quantity { get; set; } = 100;

    [Required]
    public string Status { get; set; } = "Active";
}

public class FnbForm
{
    public int FnbItemId { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập tên món")]
    [StringLength(100, ErrorMessage = "Tên món tối đa 100 ký tự")]
    public string Name { get; set; } = "";

    [StringLength(255, ErrorMessage = "Mô tả tối đa 255 ký tự")]
    public string? Description { get; set; }

    [Required(ErrorMessage = "Vui lòng chọn nhóm")]
    [StringLength(50)]
    public string Category { get; set; } = "Combo";

    [Range(1000, 10000000, ErrorMessage = "Giá không hợp lệ")]
    public decimal Price { get; set; } = 50000;

    public bool IsActive { get; set; } = true;
}

public class CinemaForm
{
    public int CinemaId { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập tên rạp")]
    [StringLength(100, ErrorMessage = "Tên rạp tối đa 100 ký tự")]
    public string CinemaName { get; set; } = "";

    [Required(ErrorMessage = "Vui lòng nhập địa chỉ")]
    [StringLength(255, ErrorMessage = "Địa chỉ tối đa 255 ký tự")]
    public string Address { get; set; } = "";

    [Required(ErrorMessage = "Vui lòng nhập số điện thoại")]
    [RegularExpression(@"^[0-9]{8,15}$", ErrorMessage = "Số điện thoại gồm 8 đến 15 chữ số")]
    public string Phone { get; set; } = "";
}

public class RoomForm
{
    public int RoomId { get; set; }

    public int CinemaId { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập tên phòng")]
    [StringLength(100, ErrorMessage = "Tên phòng tối đa 100 ký tự")]
    public string RoomName { get; set; } = "";

    [Required(ErrorMessage = "Vui lòng chọn loại phòng")]
    [StringLength(50)]
    public string RoomType { get; set; } = "2D";

    /// <summary>Số hàng ghế, chỉ dùng khi tạo phòng mới (hàng cuối là ghế đôi, từ hàng 3 trở đi là VIP).</summary>
    [Range(1, 12, ErrorMessage = "Số hàng từ 1 đến 12")]
    public int Rows { get; set; } = 5;

    [Range(1, 20, ErrorMessage = "Số ghế mỗi hàng từ 1 đến 20")]
    public int Cols { get; set; } = 10;
}

public class UserForm
{
    public int UserId { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập họ tên")]
    [StringLength(100, ErrorMessage = "Họ tên tối đa 100 ký tự")]
    public string FullName { get; set; } = "";

    [Required(ErrorMessage = "Vui lòng nhập email")]
    [EmailAddress(ErrorMessage = "Email không hợp lệ")]
    [StringLength(150, ErrorMessage = "Email tối đa 150 ký tự")]
    public string Email { get; set; } = "";

    [Required(ErrorMessage = "Vui lòng nhập số điện thoại")]
    [RegularExpression(@"^0\d{9}$", ErrorMessage = "Số điện thoại phải gồm 10 chữ số và bắt đầu bằng 0")]
    public string Phone { get; set; } = "";

    [Required(ErrorMessage = "Vui lòng nhập địa chỉ")]
    [StringLength(255, ErrorMessage = "Địa chỉ tối đa 255 ký tự")]
    public string Address { get; set; } = "";

    [Range(1, int.MaxValue, ErrorMessage = "Vui lòng chọn vai trò")]
    public int RoleId { get; set; }

    public bool IsActive { get; set; } = true;

    /// <summary>Bắt buộc khi tạo mới; khi sửa để trống nếu không đổi mật khẩu.</summary>
    [StringLength(100, ErrorMessage = "Mật khẩu tối đa 100 ký tự")]
    public string? Password { get; set; }
}
