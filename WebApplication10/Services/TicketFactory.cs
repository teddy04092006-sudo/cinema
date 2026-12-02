using Microsoft.Extensions.Options;
using QRCoder;
using WebApplication10.Infrastructure;
using WebApplication10.Models;

namespace WebApplication10.Services
{
    public static class TicketFactory
    {
        public static Ticket NewTicket(DateTime now)
        {
            var code = "TK" + now.ToString("yyMMdd") + Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();
            return new Ticket
            {
                TicketCode = code,
                Qrcode = QrDataUri(code),
                IssuedDate = now,
                TicketStatus = TicketStatuses.Valid
            };
        }

        public static string QrDataUri(string text)
        {
            using var qrGenerator = new QRCodeGenerator();
            using var qrCodeData = qrGenerator.CreateQrCode(text, QRCodeGenerator.ECCLevel.Q);
            using var qrCode = new PngByteQRCode(qrCodeData);
            return "data:image/png;base64," + Convert.ToBase64String(qrCode.GetGraphic(10));
        }
    }

    public class QrInfo
    {
        public string Image { get; set; } = "";
        public string BankName { get; set; } = "";
        public string AccountNo { get; set; } = "";
        public string AccountName { get; set; } = "";
        public string Content { get; set; } = "";
    }

    /// <summary>Tạo mã VietQR cho một đơn đang chờ thanh toán (đọc tài khoản nhận tiền từ Payment:Bank).</summary>
    public class PaymentQrService
    {
        private readonly BankOptions _bank;

        public PaymentQrService(IOptions<BankOptions> options)
        {
            _bank = options.Value;
        }

        public QrInfo Build(Booking booking)
        {
            var memo = booking.Payment?.TransactionCode ?? "";
            var payload = VietQr.BuildPayload(_bank, booking.TotalAmount, memo);
            return new QrInfo
            {
                Image = VietQr.ToPngDataUri(payload),
                BankName = _bank.BankName,
                AccountNo = _bank.AccountNumber,
                AccountName = _bank.AccountName,
                Content = VietQr.CleanMemo(memo)
            };
        }
    }
}
