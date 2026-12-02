using WebApplication10.Models;

namespace WebApplication10.Infrastructure
{
    /// <summary>Một nơi duy nhất quy định giá và các hằng số nghiệp vụ, để giao diện và máy chủ luôn tính giống nhau.</summary>
    public static class Pricing
    {
        public const decimal VipSurcharge = 15000;
        public const decimal CoupleSurcharge = 30000;
        public const int MaxSeats = 8;

        /// <summary>Giữ ghế tối đa 5 phút kể từ lần chọn ghế đầu tiên.</summary>
        public const int HoldMinutes = 5;

        /// <summary>Sau khi bấm Thanh toán bằng QR, đơn có thêm 5 phút để chuyển khoản, quá hạn sẽ bị dọn.</summary>
        public const int PaymentMinutes = 5;

        /// <summary>Khi khách báo đã chuyển khoản, đơn được giữ thêm tối thiểu ngần này phút để nhân viên kịp đối chiếu sao kê.</summary>
        public const int ReviewMinutes = 30;

        /// <summary>Chỉ đổi/trả vé khi còn ít nhất ngần này giờ nữa đến giờ chiếu.</summary>
        public const int CancelBeforeHours = 2;

        public const int MaxFnbPerItem = 20;

        /// <summary>Cho vào rạp sớm nhất trước giờ chiếu ngần này phút.</summary>
        public const int EntryEarlyMinutes = 60;

        /// <summary>Thời gian dọn phòng giữa hai suất.</summary>
        public const int CleaningMinutes = 15;

        public static decimal Surcharge(string? seatType) => seatType switch
        {
            "VIP" => VipSurcharge,
            "Couple" => CoupleSurcharge,
            _ => 0
        };

        public static decimal SeatPrice(decimal basePrice, string? seatType) => basePrice + Surcharge(seatType);

        public static decimal Discount(decimal subtotal, Promotion promo)
        {
            var d = promo.DiscountType == "Percentage"
                ? Math.Round(subtotal * promo.DiscountValue / 100m, 0)
                : promo.DiscountValue;
            return Math.Min(Math.Max(d, 0), subtotal);
        }
    }
}
