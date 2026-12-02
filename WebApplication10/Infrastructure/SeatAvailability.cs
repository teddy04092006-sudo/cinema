using Microsoft.EntityFrameworkCore;
using WebApplication10.Models;

namespace WebApplication10.Infrastructure
{
    public static class SeatAvailability
    {
        /// <summary>
        /// Chi tiết đơn đang chiếm ghế: đơn đã thanh toán, hoặc đơn chờ thanh toán còn hạn.
        /// Đơn Pending đã quá hạn không còn chiếm ghế dù chưa kịp bị dọn.
        /// </summary>
        public static IQueryable<BookingDetail> Occupying(this IQueryable<BookingDetail> query, DateTime now) =>
            query.Where(d => d.Booking.BookingStatus == BookingStatuses.Completed
                          || (d.Booking.BookingStatus == BookingStatuses.Pending && d.Booking.ExpiresAt > now));
    }
}
