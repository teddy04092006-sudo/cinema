using Microsoft.EntityFrameworkCore;
using WebApplication10.Infrastructure;
using WebApplication10.Models;

namespace WebApplication10.Services
{
    public class ShiftTotals
    {
        public decimal Cash { get; set; }
        public decimal Transfer { get; set; }
        public int Orders { get; set; }
        public int Tickets { get; set; }
        public int PendingOrders { get; set; }
    }

    public class ShiftResult
    {
        public bool Ok { get; set; }
        public string? Error { get; set; }
        public Shift? Shift { get; set; }
        public static ShiftResult Fail(string e) => new() { Error = e };
    }

    /// <summary>Mở ca / đóng ca của nhân viên quầy. Đóng ca chốt doanh thu tiền mặt và chuyển khoản của các đơn POS trong ca.</summary>
    public class ShiftService
    {
        private readonly CinemaTicketContext _db;

        public ShiftService(CinemaTicketContext db)
        {
            _db = db;
        }

        public Task<Shift?> GetOpenAsync(int staffId) =>
            _db.Shifts.FirstOrDefaultAsync(s => s.StaffId == staffId && s.Status == ShiftStatuses.Open);

        public async Task<ShiftTotals> ComputeTotalsAsync(int shiftId)
        {
            var now = DateTime.Now;
            var rows = await _db.Bookings.AsNoTracking()
                .Where(b => b.ShiftId == shiftId && b.BookingStatus == BookingStatuses.Completed)
                .Select(b => new { b.TotalAmount, Method = b.Payment!.PaymentMethod, Tickets = b.BookingDetails.Count })
                .ToListAsync();

            var pending = await _db.Bookings.CountAsync(b => b.ShiftId == shiftId
                && b.BookingStatus == BookingStatuses.Pending && b.ExpiresAt > now);

            return new ShiftTotals
            {
                Cash = rows.Where(r => r.Method == PayMethods.CashName).Sum(r => r.TotalAmount),
                Transfer = rows.Where(r => r.Method != PayMethods.CashName).Sum(r => r.TotalAmount),
                Orders = rows.Count,
                Tickets = rows.Sum(r => r.Tickets),
                PendingOrders = pending
            };
        }

        public async Task<ShiftResult> OpenAsync(int staffId, decimal openingCash)
        {
            if (openingCash < 0) return ShiftResult.Fail("Tiền đầu ca không được âm.");
            if (await GetOpenAsync(staffId) != null) return ShiftResult.Fail("Bạn đang có một ca chưa đóng.");

            var shift = new Shift
            {
                StaffId = staffId,
                OpenedAt = DateTime.Now,
                OpeningCash = openingCash,
                ExpectedCash = openingCash,
                Status = ShiftStatuses.Open
            };
            _db.Shifts.Add(shift);
            await _db.SaveChangesAsync();
            return new ShiftResult { Ok = true, Shift = shift };
        }

        public async Task<ShiftResult> CloseAsync(int shiftId, int staffId, decimal countedCash, string? note)
        {
            var shift = await _db.Shifts.FirstOrDefaultAsync(s => s.ShiftId == shiftId);
            if (shift == null || shift.StaffId != staffId) return ShiftResult.Fail("Không tìm thấy ca làm việc của bạn.");
            if (shift.Status != ShiftStatuses.Open) return ShiftResult.Fail("Ca này đã được đóng.");
            if (countedCash < 0) return ShiftResult.Fail("Số tiền đếm được không được âm.");

            var totals = await ComputeTotalsAsync(shiftId);
            if (totals.PendingOrders > 0)
                return ShiftResult.Fail($"Còn {totals.PendingOrders} đơn QR đang chờ thanh toán. Hãy xác nhận hoặc hủy trước khi đóng ca.");

            shift.CashSales = totals.Cash;
            shift.TransferSales = totals.Transfer;
            shift.OrderCount = totals.Orders;
            shift.TicketCount = totals.Tickets;
            shift.ExpectedCash = shift.OpeningCash + totals.Cash;
            shift.CountedCash = countedCash;
            shift.Difference = countedCash - shift.ExpectedCash;
            shift.Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
            shift.ClosedAt = DateTime.Now;
            shift.Status = ShiftStatuses.Closed;

            await _db.SaveChangesAsync();
            return new ShiftResult { Ok = true, Shift = shift };
        }
    }
}
