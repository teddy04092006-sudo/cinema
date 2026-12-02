namespace WebApplication10.Models
{
    public class SeatLine
    {
        public Seat Seat { get; set; } = null!;
        public decimal Price { get; set; }
    }

    public class CheckoutViewModel
    {
        public Showtime Showtime { get; set; } = null!;
        public List<SeatLine> Lines { get; set; } = new();
        public decimal Subtotal { get; set; }
        public DateTime ExpiresAt { get; set; }
        public List<Promotion> Promotions { get; set; } = new();
        public List<FnbItem> FnbItems { get; set; } = new();
        public bool IsPos { get; set; }

        /// <summary>Số dư Ví AOV của khách đang đặt vé online (null với POS, vì khách vãng lai không có ví).</summary>
        public decimal? WalletBalance { get; set; }
    }

    public class TopMovie { public string Title { get; set; } = ""; public int Tickets { get; set; } public decimal Revenue { get; set; } }
    public class RecentBooking
    {
        public int BookingId { get; set; }
        public string Customer { get; set; } = "";
        public string Movie { get; set; } = "";
        public int Seats { get; set; }
        public decimal Total { get; set; }
        public string Status { get; set; } = "";
        public DateTime Date { get; set; }
    }
    public class DayRevenue { public DateTime Day { get; set; } public decimal Amount { get; set; } }

    public class AdminDashboardViewModel
    {
        public int PendingChangeRequests { get; set; }
        public int OpenShifts { get; set; }
        public int PendingPayments { get; set; }
        public int SubmittedPayments { get; set; }
        /// <summary>Doanh thu thuần hôm nay = bán − hoàn tiền (theo sổ doanh thu).</summary>
        public decimal RevenueToday { get; set; }
        /// <summary>Doanh thu thuần từ trước đến nay.</summary>
        public decimal RevenueTotal { get; set; }
        public decimal RefundToday { get; set; }
        public decimal RefundTotal { get; set; }
        public int TicketsSold { get; set; }
        public int BookingCount { get; set; }
        public List<TopMovie> TopMovies { get; set; } = new();
        public List<RecentBooking> Recent { get; set; } = new();
        public List<DayRevenue> Last7Days { get; set; } = new();
    }

    /// <summary>Trang Ví AOV của khách: số dư và lịch sử giao dịch.</summary>
    public class WalletViewModel
    {
        public decimal Balance { get; set; }
        public decimal TotalRefunded { get; set; }
        public decimal TotalSpent { get; set; }
        public List<WalletTransaction> Items { get; set; } = new();
        public int Page { get; set; } = 1;
        public int PageSize { get; set; } = 20;
        public int TotalItems { get; set; }
        public int TotalPages => Math.Max(1, (int)Math.Ceiling(TotalItems / (double)PageSize));
    }

    public class HomeIndexViewModel
    {
        public List<Movie> Featured { get; set; } = new();   // 4 phim nổi bật cho hero
        public List<Movie> Movies { get; set; } = new();     // phim của trang hiện tại
        public List<string> Genres { get; set; } = new();
        public string Status { get; set; } = "now";          // "now" | "soon"
        public string? Genre { get; set; }
        public string? Q { get; set; }
        public DateOnly? From { get; set; }                  // lọc theo ngày phát hành: từ ngày
        public DateOnly? To { get; set; }                    // lọc theo ngày phát hành: đến ngày
        public int Page { get; set; } = 1;
        public int PageSize { get; set; } = 12;
        public int TotalItems { get; set; }
        public int NowCount { get; set; }
        public int SoonCount { get; set; }
        public int TotalPages => Math.Max(1, (int)Math.Ceiling(TotalItems / (double)PageSize));
        public int FirstItem => TotalItems == 0 ? 0 : (Page - 1) * PageSize + 1;
        public int LastItem => Math.Min(Page * PageSize, TotalItems);
    }

    /// <summary>Dữ liệu cho trang chọn ghế (dùng chung cho đặt online và POS).</summary>
    public class SeatPickerViewModel
    {
        public Showtime Showtime { get; set; } = null!;
        public List<Seat> Seats { get; set; } = new();
        public HashSet<int> Booked { get; set; } = new();
        public HashSet<int> Held { get; set; } = new();
        public HashSet<int> Mine { get; set; } = new();
        public int? SecondsLeft { get; set; }
        public string NextUrl { get; set; } = "";
        public string BackUrl { get; set; } = "";
        public string NextLabel { get; set; } = "Tiếp tục thanh toán";
        public bool IsPos { get; set; }
    }

    public class PosShowtimeGroup
    {
        public Movie Movie { get; set; } = null!;
        public List<Showtime> Showtimes { get; set; } = new();
    }

    public class PosIndexViewModel
    {
        public Shift? Shift { get; set; }
        public DateTime Date { get; set; }
        public List<PosShowtimeGroup> Groups { get; set; } = new();
        public Dictionary<int, int> FreeSeats { get; set; } = new();
    }
}
