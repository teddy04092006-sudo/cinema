using WebApplication10.Infrastructure;
using WebApplication10.Models;

namespace WebApplication10.Services
{
    /// <summary>
    /// Ghi sổ doanh thu (bảng REVENUE_TRANSACTION). Các hàm chỉ THÊM dòng vào DbContext, không gọi SaveChanges:
    /// dòng sổ được lưu cùng một lần lưu (cùng transaction) với việc đổi trạng thái đơn, nên sổ và đơn không bao giờ lệch nhau.
    /// </summary>
    public static class Ledger
    {
        /// <summary>Ghi một dòng BÁN (số dương) khi đơn chuyển sang Completed. Đơn 0 đồng không cần ghi.</summary>
        public static RevenueTransaction? RecordSale(CinemaTicketContext db, Booking booking, string paymentMethod, DateTime at, int? byUserId)
        {
            if (booking.TotalAmount <= 0) return null;

            var row = new RevenueTransaction
            {
                Type = RevenueTypes.Sale,
                Amount = booking.TotalAmount,
                Booking = booking,
                ShiftId = booking.ShiftId,
                Channel = booking.Channel,
                PaymentMethod = paymentMethod,
                CreatedAt = at,
                CreatedByUserId = byUserId
            };
            db.RevenueTransactions.Add(row);
            return row;
        }

        /// <summary>Ghi một dòng HOÀN (số âm) đúng lúc duyệt hoàn tiền. <paramref name="amount"/> truyền vào là số dương.</summary>
        public static RevenueTransaction? RecordRefund(CinemaTicketContext db, Booking booking, decimal amount, string paymentMethod,
            DateTime at, int? byUserId, string? note)
        {
            if (amount <= 0) return null;

            var row = new RevenueTransaction
            {
                Type = RevenueTypes.Refund,
                Amount = -amount,
                Booking = booking,
                ShiftId = booking.ShiftId,   // ca đã bán đơn này (nếu là đơn POS), để truy vết
                Channel = booking.Channel,
                PaymentMethod = paymentMethod,
                CreatedAt = at,
                CreatedByUserId = byUserId,
                Note = note
            };
            db.RevenueTransactions.Add(row);
            return row;
        }
    }
}
