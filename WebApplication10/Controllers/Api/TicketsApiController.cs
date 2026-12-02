using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using WebApplication10.Infrastructure;
using WebApplication10.Services;

namespace WebApplication10.Controllers.Api
{
    public class TicketApiOptions
    {
        /// <summary>Khóa cho máy quét/thiết bị soát vé, gửi trong header X-Api-Key. Để trống = tắt đăng nhập bằng khóa.</summary>
        public string ApiKey { get; set; } = "";
    }

    public class VerifyTicketRequest
    {
        /// <summary>Mã vé (nội dung mã QR trên vé), ví dụ TK261104AB12CD34.</summary>
        public string? Code { get; set; }
    }

    /// <summary>
    /// POST /api/v1/tickets/verify  { "code": "TK..." }
    /// Xác thực bằng một trong hai cách: cookie đăng nhập của Staff/Manager/Admin, hoặc header X-Api-Key.
    /// Trả về: 200 vé hợp lệ (đã đánh dấu Used); 404 không có vé; 409 vé đã dùng/đã hủy/chưa tới giờ/hết giờ;
    /// 400 thiếu mã; 401 chưa xác thực; 403 không đủ quyền.
    /// </summary>
    [ApiController]
    [Route("api/v1/tickets")]
    public class TicketsApiController : ControllerBase
    {
        private readonly TicketVerifier _verifier;
        private readonly TicketApiOptions _options;

        public TicketsApiController(TicketVerifier verifier, IOptions<TicketApiOptions> options)
        {
            _verifier = verifier;
            _options = options.Value;
        }

        [HttpPost("verify")]
        public async Task<IActionResult> Verify([FromBody] VerifyTicketRequest request)
        {
            int? verifierId = null;

            if (User.Identity?.IsAuthenticated == true)
            {
                if (!User.IsStaffUp())
                    return StatusCode(StatusCodes.Status403Forbidden, new { valid = false, code = "FORBIDDEN", message = "Chỉ nhân viên mới được soát vé." });
                verifierId = User.GetUserId();
            }
            else if (!ApiKeyValid())
            {
                return Unauthorized(new { valid = false, code = "UNAUTHORIZED", message = "Cần đăng nhập nhân viên hoặc gửi header X-Api-Key hợp lệ." });
            }

            var result = await _verifier.VerifyAsync(request?.Code, verifierId);
            return StatusCode(result.HttpStatus, new
            {
                valid = result.Valid,
                code = result.Code,
                message = result.Message,
                ticket = result.Ticket
            });
        }

        private bool ApiKeyValid()
        {
            if (string.IsNullOrEmpty(_options.ApiKey)) return false;
            if (!Request.Headers.TryGetValue("X-Api-Key", out var provided)) return false;

            var a = Encoding.UTF8.GetBytes(provided.ToString());
            var b = Encoding.UTF8.GetBytes(_options.ApiKey);
            return CryptographicOperations.FixedTimeEquals(a, b);   // so sánh thời gian không đổi, chống dò khóa
        }
    }
}
