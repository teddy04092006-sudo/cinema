using System.Security.Claims;

namespace WebApplication10.Infrastructure
{
    /// <summary>4 vai trò của hệ thống.</summary>
    public static class AppRoles
    {
        public const string Admin = "Admin";
        public const string Manager = "Manager";
        public const string Staff = "Staff";
        public const string Customer = "Customer";

        /// <summary>Nhân viên quầy trở lên (POS, soát vé, xác nhận thanh toán, đóng ca).</summary>
        public const string StaffUp = "Staff,Manager,Admin";

        /// <summary>Quản lý trở lên (duyệt đổi/trả vé, báo cáo, quản lý phim - suất chiếu - khuyến mãi - F&amp;B).</summary>
        public const string ManagerUp = "Manager,Admin";

        /// <summary>Chỉ khách hàng: đặt vé online, xem "Vé của tôi". Quản lý và Admin KHÔNG có các quyền này.</summary>
        public const string CustomerOnly = "Customer";

        /// <summary>Chỉ nhân viên quầy: bán vé tại quầy (POS) và mở/đóng ca. Quản lý và Admin chỉ giám sát, không bán vé.</summary>
        public const string StaffOnly = "Staff";

        /// <summary>Khách hoặc nhân viên quầy: giữ ghế (khách tự chọn, nhân viên chọn thay khách tại quầy) và gửi yêu cầu đổi/trả vé.</summary>
        public const string CustomerOrStaff = "Customer,Staff";

        public static readonly string[] All = { Admin, Manager, Staff, Customer };

        public static string Label(string? role) => role switch
        {
            Admin => "Quản trị viên",
            Manager => "Quản lý",
            Staff => "Nhân viên quầy",
            Customer => "Khách hàng",
            _ => role ?? ""
        };
    }

    public static class BookingStatuses
    {
        public const string Pending = "Pending";       // chờ thanh toán (đang giữ ghế đến ExpiresAt)
        public const string Completed = "Completed";   // đã thanh toán, đã phát hành vé
        public const string Cancelled = "Cancelled";   // khách/nhân viên hủy đơn chưa thanh toán (và đơn cũ)
        public const string Expired = "Expired";       // quá hạn thanh toán, đã bị dọn
        public const string Refunded = "Refunded";     // đã trả vé, Manager đã duyệt

        public static string Label(string? s) => s switch
        {
            Pending => "Chờ thanh toán",
            Completed => "Đã thanh toán",
            Cancelled => "Đã hủy",
            Expired => "Hết hạn thanh toán",
            Refunded => "Đã hoàn tiền",
            _ => s ?? ""
        };

        public static string Badge(string? s) => s switch
        {
            Completed => "b-ok",
            Pending => "b-mid",
            _ => "b-bad"
        };
    }

    public static class PaymentStatuses
    {
        public const string Pending = "Pending";
        /// <summary>Khách đã bấm "Tôi đã chuyển khoản"; đang chờ nhân viên/quản lý đối chiếu và xác nhận. Chưa có vé.</summary>
        public const string Submitted = "Submitted";
        public const string Success = "Success";
        public const string Failed = "Failed";
        public const string Refunded = "Refunded";

        public static string Label(string? s) => s switch
        {
            Pending => "Chưa chuyển khoản",
            Submitted => "Chờ nhân viên xác nhận",
            Success => "Đã nhận tiền",
            Failed => "Thất bại",
            Refunded => "Đã hoàn tiền",
            _ => s ?? ""
        };
    }

    public static class TicketStatuses
    {
        public const string Valid = "Valid";
        public const string Used = "Used";
        public const string Cancelled = "Cancelled";

        public static string Label(string? s) => s switch
        {
            Valid => "Còn hiệu lực",
            Used => "Đã sử dụng",
            _ => "Đã hủy"
        };
    }

    public static class LockStatuses
    {
        public const string Locked = "Locked";
        public const string Released = "Released";
        public const string Consumed = "Consumed";
        public const string Expired = "Expired";
    }

    public static class Channels
    {
        public const string Online = "Online";
        public const string Pos = "POS";
    }

    public static class PayMethods
    {
        public const string QrKey = "vietqr";
        public const string CashKey = "cash";
        public const string WalletKey = "wallet";
        public const string QrName = "Thanh toán bằng mã QR";
        public const string CashName = "Tiền mặt tại quầy";
        public const string WalletName = "Ví AOV";

        public static string? NameOf(string? key) => key switch
        {
            QrKey => QrName,
            CashKey => CashName,
            WalletKey => WalletName,
            _ => null
        };
    }

    /// <summary>Loại giao dịch trong lịch sử Ví AOV.</summary>
    public static class WalletTypes
    {
        public const string Refund = "Refund";     // tiền hoàn từ vé đã trả, cộng vào ví
        public const string Payment = "Payment";   // thanh toán đơn vé bằng ví, trừ khỏi ví

        public static string Label(string? t) => t == Refund ? "Hoàn tiền trả vé" : "Thanh toán đơn vé";
    }

    /// <summary>Loại dòng trong sổ doanh thu.</summary>
    public static class RevenueTypes
    {
        public const string Sale = "Sale";         // bán: số dương
        public const string Refund = "Refund";     // hoàn: số âm

        public static string Label(string? t) => t == Refund ? "Hoàn tiền" : "Bán vé";
    }

    /// <summary>Tiền hoàn đi đâu khi Manager duyệt trả vé.</summary>
    public static class RefundMethods
    {
        public const string Wallet = "Wallet";     // đơn online: cộng vào Ví AOV của khách
        public const string Counter = "Counter";   // đơn mua tại quầy (khách vãng lai không có ví): hoàn trực tiếp tại quầy
        public const string Manual = "Manual";     // đơn hoàn trước khi có ví: tiền xử lý ngoài hệ thống

        public static string Label(string? m) => m switch
        {
            Wallet => "Vào Ví AOV",
            Counter => "Hoàn trực tiếp tại quầy",
            Manual => "Xử lý ngoài hệ thống",
            _ => ""
        };
    }

    public static class ChangeTypes
    {
        public const string Refund = "Refund";
        public const string Exchange = "Exchange";

        public static string Label(string? s) => s == Exchange ? "Đổi suất" : "Trả vé";
    }

    public static class ChangeStatuses
    {
        public const string Pending = "Pending";
        public const string Approved = "Approved";
        public const string Rejected = "Rejected";
        public const string Cancelled = "Cancelled";

        public static string Label(string? s) => s switch
        {
            Pending => "Chờ duyệt",
            Approved => "Đã duyệt",
            Rejected => "Bị từ chối",
            Cancelled => "Đã rút lại",
            _ => s ?? ""
        };

        public static string Badge(string? s) => s switch
        {
            Approved => "b-ok",
            Pending => "b-mid",
            _ => "b-bad"
        };
    }

    public static class ShiftStatuses
    {
        public const string Open = "Open";
        public const string Closed = "Closed";
    }

    public static class ClaimsExtensions
    {
        public static int GetUserId(this ClaimsPrincipal user) =>
            int.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : 0;

        public static bool IsStaffUp(this ClaimsPrincipal user) =>
            user.IsInRole(AppRoles.Staff) || user.IsInRole(AppRoles.Manager) || user.IsInRole(AppRoles.Admin);

        public static bool IsCustomer(this ClaimsPrincipal user) => user.IsInRole(AppRoles.Customer);

        public static bool IsStaffOnly(this ClaimsPrincipal user) => user.IsInRole(AppRoles.Staff);

        public static bool IsManagerUp(this ClaimsPrincipal user) =>
            user.IsInRole(AppRoles.Manager) || user.IsInRole(AppRoles.Admin);
    }
}
