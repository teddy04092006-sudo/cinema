using System.Text;
using Microsoft.EntityFrameworkCore;
using WebApplication10.Infrastructure;
using WebApplication10.Models;

namespace WebApplication10.Services
{
    public class ReportRow
    {
        public string Label { get; set; } = "";
        public int Count { get; set; }

        /// <summary>Doanh thu gộp (tổng các dòng Sale).</summary>
        public decimal Amount { get; set; }

        /// <summary>Tiền hoàn (số dương, tổng các dòng Refund). Chỉ các khối tính từ sổ doanh thu mới có.</summary>
        public decimal Refund { get; set; }

        public decimal Net => Amount - Refund;
    }

    public class SalesReport
    {
        public DateTime From { get; set; }
        public DateTime To { get; set; }

        /// <summary>Doanh thu gộp = tổng Sale trong kỳ.</summary>
        public decimal Revenue { get; set; }

        /// <summary>Doanh thu thuần = doanh thu gộp - hoàn tiền.</summary>
        public decimal NetRevenue => Revenue - RefundTotal;

        public decimal TicketRevenue { get; set; }
        public decimal FnbRevenue { get; set; }
        public decimal Discount { get; set; }
        public int Orders { get; set; }
        public int Tickets { get; set; }
        public int RefundCount { get; set; }

        /// <summary>Tổng tiền đã hoàn trong kỳ (số dương), tính theo ngày duyệt hoàn.</summary>
        public decimal RefundTotal { get; set; }

        public List<ReportRow> ByDay { get; set; } = new();
        public List<ReportRow> ByMovie { get; set; } = new();
        public List<ReportRow> ByChannel { get; set; } = new();
        public List<ReportRow> ByMethod { get; set; } = new();
        public List<ReportRow> ByStaff { get; set; } = new();
        public List<ReportRow> TopFnb { get; set; } = new();
    }

    public class LedgerRow
    {
        public int Id { get; set; }
        public DateTime CreatedAt { get; set; }
        public string Type { get; set; } = "";
        public decimal Amount { get; set; }
        public int BookingId { get; set; }
        public string Customer { get; set; } = "";
        public string Channel { get; set; } = "";
        public string PaymentMethod { get; set; } = "";
        public int? ShiftId { get; set; }
        public string CreatedBy { get; set; } = "";
        public string? Note { get; set; }
    }

    public class LedgerPage
    {
        public DateTime From { get; set; }
        public DateTime To { get; set; }
        public string? Type { get; set; }
        public List<LedgerRow> Rows { get; set; } = new();
        public decimal Gross { get; set; }
        public decimal Refund { get; set; }
        public decimal Net => Gross - Refund;
        public int SaleCount { get; set; }
        public int RefundCount { get; set; }
        public bool Truncated { get; set; }
    }

    /// <summary>Báo cáo doanh thu tính từ sổ doanh thu (REVENUE_TRANSACTION): doanh thu gộp, hoàn tiền và doanh thu thuần theo ngày giao dịch.</summary>
    public class ReportService
    {
        private readonly CinemaTicketContext _db;

        public ReportService(CinemaTicketContext db)
        {
            _db = db;
        }

        public const int LedgerPageLimit = 500;

        /// <param name="dateFrom">Ngày bắt đầu (bao gồm).</param>
        /// <param name="dateTo">Ngày kết thúc (bao gồm).</param>
        public async Task<SalesReport> BuildAsync(DateTime dateFrom, DateTime dateTo)
        {
            var start = dateFrom.Date;
            var end = dateTo.Date.AddDays(1);

            var report = new SalesReport { From = start, To = dateTo.Date };

            // Mọi con số lấy từ SỔ DOANH THU theo ngày giao dịch: Sale (+) lúc đơn được thanh toán, Refund (−) lúc duyệt hoàn tiền
            var rows = await _db.RevenueTransactions.AsNoTracking()
                .Where(r => r.CreatedAt >= start && r.CreatedAt < end)
                .Select(r => new
                {
                    r.Type,
                    r.Amount,
                    r.Channel,
                    r.PaymentMethod,
                    r.CreatedAt,
                    Discount = r.Booking.DiscountAmount,
                    Staff = r.Booking.Staff != null ? r.Booking.Staff.FullName : null
                })
                .ToListAsync();

            var sales = rows.Where(r => r.Type == RevenueTypes.Sale).ToList();
            var refunds = rows.Where(r => r.Type == RevenueTypes.Refund).ToList();

            report.Revenue = sales.Sum(r => r.Amount);
            report.Discount = sales.Sum(r => r.Discount);
            report.Orders = sales.Count;
            report.RefundCount = refunds.Count;
            report.RefundTotal = -refunds.Sum(r => r.Amount);

            // Các đơn được bán trong kỳ (truy vấn con, không kéo danh sách mã đơn về bộ nhớ)
            var soldIds = _db.RevenueTransactions
                .Where(r => r.Type == RevenueTypes.Sale && r.CreatedAt >= start && r.CreatedAt < end)
                .Select(r => r.BookingId);

            report.Tickets = await _db.BookingDetails.CountAsync(d => soldIds.Contains(d.BookingId));
            report.FnbRevenue = await _db.OrderItems
                .Where(o => soldIds.Contains(o.BookingId))
                .SumAsync(o => (decimal?)(o.Quantity * o.UnitPrice)) ?? 0;
            report.TicketRevenue = report.Revenue - report.FnbRevenue;

            // Theo ngày giao dịch (nhóm trong bộ nhớ để tránh phụ thuộc cách SQL Server cắt ngày)
            for (var d = start; d < end; d = d.AddDays(1))
            {
                var s = sales.Where(x => x.CreatedAt.Date == d).ToList();
                var f = refunds.Where(x => x.CreatedAt.Date == d).ToList();
                report.ByDay.Add(new ReportRow
                {
                    Label = d.ToString("dd/MM"),
                    Count = s.Count,
                    Amount = s.Sum(x => x.Amount),
                    Refund = -f.Sum(x => x.Amount)
                });
            }

            report.ByChannel = Group(rows.Select(r => (r.Channel, r.Type, r.Amount)));
            report.ByMethod = Group(rows.Select(r => (r.PaymentMethod, r.Type, r.Amount)));
            report.ByStaff = Group(rows.Where(r => r.Staff != null).Select(r => (r.Staff!, r.Type, r.Amount)))
                .OrderByDescending(r => r.Net).ToList();

            report.ByMovie = await _db.BookingDetails.AsNoTracking()
                .Where(d => soldIds.Contains(d.BookingId))
                .GroupBy(d => d.Booking.Showtime.Movie.Title)
                .Select(g => new ReportRow { Label = g.Key, Count = g.Count(), Amount = g.Sum(d => d.Price) })
                .OrderByDescending(r => r.Amount).Take(10).ToListAsync();

            report.TopFnb = await _db.OrderItems.AsNoTracking()
                .Where(o => soldIds.Contains(o.BookingId))
                .GroupBy(o => o.FnbItem.Name)
                .Select(g => new ReportRow { Label = g.Key, Count = g.Sum(o => o.Quantity), Amount = g.Sum(o => o.Quantity * o.UnitPrice) })
                .OrderByDescending(r => r.Amount).Take(10).ToListAsync();

            return report;
        }

        /// <summary>Gộp các dòng sổ theo nhóm: Count = số lần bán, Amount = tổng bán, Refund = tổng hoàn (số dương).</summary>
        private static List<ReportRow> Group(IEnumerable<(string Key, string Type, decimal Amount)> items) =>
            items.GroupBy(x => x.Key)
                .Select(g => new ReportRow
                {
                    Label = g.Key,
                    Count = g.Count(x => x.Type == RevenueTypes.Sale),
                    Amount = g.Where(x => x.Type == RevenueTypes.Sale).Sum(x => x.Amount),
                    Refund = -g.Where(x => x.Type == RevenueTypes.Refund).Sum(x => x.Amount)
                })
                .OrderByDescending(r => r.Net)
                .ToList();

        /// <summary>Sổ doanh thu: từng lần bán và từng lần hoàn tiền trong kỳ (mới nhất trước). type = Sale/Refund để lọc.</summary>
        public async Task<LedgerPage> LedgerAsync(DateTime dateFrom, DateTime dateTo, string? type)
        {
            var start = dateFrom.Date;
            var end = dateTo.Date.AddDays(1);
            type = type is RevenueTypes.Sale or RevenueTypes.Refund ? type : null;

            var inRange = _db.RevenueTransactions.AsNoTracking().Where(r => r.CreatedAt >= start && r.CreatedAt < end);
            var page = new LedgerPage { From = start, To = dateTo.Date, Type = type };

            page.Gross = await inRange.Where(r => r.Type == RevenueTypes.Sale).SumAsync(r => (decimal?)r.Amount) ?? 0;
            page.Refund = -(await inRange.Where(r => r.Type == RevenueTypes.Refund).SumAsync(r => (decimal?)r.Amount) ?? 0);
            page.SaleCount = await inRange.CountAsync(r => r.Type == RevenueTypes.Sale);
            page.RefundCount = await inRange.CountAsync(r => r.Type == RevenueTypes.Refund);

            var list = type == null ? inRange : inRange.Where(r => r.Type == type);
            page.Truncated = (type == null ? page.SaleCount + page.RefundCount : (type == RevenueTypes.Sale ? page.SaleCount : page.RefundCount)) > LedgerPageLimit;
            page.Rows = await list.OrderByDescending(r => r.CreatedAt).ThenByDescending(r => r.RevenueTransactionId)
                .Take(LedgerPageLimit)
                .Select(r => new LedgerRow
                {
                    Id = r.RevenueTransactionId,
                    CreatedAt = r.CreatedAt,
                    Type = r.Type,
                    Amount = r.Amount,
                    BookingId = r.BookingId,
                    Customer = r.Booking.Channel == Channels.Pos ? "Mua tại quầy" : r.Booking.User.FullName,
                    Channel = r.Channel,
                    PaymentMethod = r.PaymentMethod,
                    ShiftId = r.ShiftId,
                    CreatedBy = r.CreatedBy != null ? r.CreatedBy.FullName : "",
                    Note = r.Note
                })
                .ToListAsync();
            return page;
        }

        /// <summary>Xuất toàn bộ sổ doanh thu trong kỳ ra CSV.</summary>
        public async Task<byte[]> ExportLedgerCsvAsync(DateTime dateFrom, DateTime dateTo)
        {
            var start = dateFrom.Date;
            var end = dateTo.Date.AddDays(1);

            var rows = await _db.RevenueTransactions.AsNoTracking()
                .Where(r => r.CreatedAt >= start && r.CreatedAt < end)
                .OrderBy(r => r.CreatedAt).ThenBy(r => r.RevenueTransactionId)
                .Select(r => new
                {
                    r.RevenueTransactionId,
                    r.CreatedAt,
                    r.Type,
                    r.Amount,
                    r.BookingId,
                    r.Channel,
                    r.PaymentMethod,
                    r.ShiftId,
                    By = r.CreatedBy != null ? r.CreatedBy.FullName : "",
                    r.Note
                })
                .ToListAsync();

            var sb = new StringBuilder();
            sb.AppendLine("Mã dòng,Thời điểm,Loại,Số tiền,Mã đơn,Kênh,Phương thức,Ca,Người thực hiện,Ghi chú");
            foreach (var r in rows)
            {
                sb.AppendLine(string.Join(",", new[]
                {
                    r.RevenueTransactionId.ToString(),
                    r.CreatedAt.ToString("yyyy-MM-dd HH:mm"),
                    Csv(RevenueTypes.Label(r.Type)),
                    ((long)r.Amount).ToString(),
                    r.BookingId.ToString(),
                    Csv(r.Channel),
                    Csv(r.PaymentMethod),
                    r.ShiftId?.ToString() ?? "",
                    Csv(r.By),
                    Csv(r.Note)
                }));
            }
            return WithBom(sb.ToString());
        }

        private static byte[] WithBom(string text)
        {
            var preamble = Encoding.UTF8.GetPreamble();
            var body = Encoding.UTF8.GetBytes(text);
            var all = new byte[preamble.Length + body.Length];
            Buffer.BlockCopy(preamble, 0, all, 0, preamble.Length);
            Buffer.BlockCopy(body, 0, all, preamble.Length, body.Length);
            return all;
        }

        /// <summary>Xuất danh sách đơn trong khoảng ngày ra CSV (Excel mở được tiếng Việt nhờ BOM).</summary>
        public async Task<byte[]> ExportOrdersCsvAsync(DateTime dateFrom, DateTime dateTo)
        {
            var start = dateFrom.Date;
            var end = dateTo.Date.AddDays(1);

            var rows = await _db.Bookings.AsNoTracking()
                .Where(b => b.BookingDate >= start && b.BookingDate < end)
                .OrderBy(b => b.BookingDate)
                .Select(b => new
                {
                    b.BookingId,
                    b.BookingDate,
                    Customer = b.User.FullName,
                    Movie = b.Showtime.Movie.Title,
                    b.Showtime.StartTime,
                    Seats = b.BookingDetails.Count,
                    b.Channel,
                    Method = b.Payment!.PaymentMethod,
                    Staff = b.Staff != null ? b.Staff.FullName : "",
                    b.DiscountAmount,
                    b.TotalAmount,
                    b.BookingStatus
                })
                .ToListAsync();

            var sb = new StringBuilder();
            sb.AppendLine("Mã đơn,Thời gian đặt,Khách hàng,Phim,Suất chiếu,Số ghế,Kênh,Phương thức,Nhân viên,Giảm giá,Tổng tiền,Trạng thái");
            foreach (var r in rows)
            {
                sb.AppendLine(string.Join(",", new[]
                {
                    r.BookingId.ToString(),
                    r.BookingDate.ToString("yyyy-MM-dd HH:mm"),
                    Csv(r.Customer),
                    Csv(r.Movie),
                    r.StartTime.ToString("yyyy-MM-dd HH:mm"),
                    r.Seats.ToString(),
                    Csv(r.Channel),
                    Csv(r.Method),
                    Csv(r.Staff),
                    ((long)r.DiscountAmount).ToString(),
                    ((long)r.TotalAmount).ToString(),
                    Csv(BookingStatuses.Label(r.BookingStatus))
                }));
            }

            return WithBom(sb.ToString());
        }

        private static string Csv(string? s)
        {
            s ??= "";
            // Chống "CSV injection": ô bắt đầu bằng = + - @ có thể bị Excel hiểu là công thức
            if (s.Length > 0 && "=+-@".IndexOf(s[0]) >= 0) s = "'" + s;
            return "\"" + s.Replace("\"", "\"\"") + "\"";
        }
    }
}
