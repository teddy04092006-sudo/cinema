using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WebApplication10.Infrastructure;
using WebApplication10.Models;

namespace WebApplication10.Controllers
{
    /// <summary>Ví AOV của khách: xem số dư và lịch sử. Tiền vào ví khi Manager duyệt trả vé, và dùng để thanh toán khi đặt vé online.</summary>
    [Authorize(Roles = AppRoles.CustomerOnly)]
    public class WalletController : Controller
    {
        private const int PageSize = 20;

        private readonly CinemaTicketContext _context;

        public WalletController(CinemaTicketContext context)
        {
            _context = context;
        }

        public async Task<IActionResult> Index(int page = 1)
        {
            var me = User.GetUserId();
            var history = _context.WalletTransactions.AsNoTracking().Where(t => t.UserId == me);

            var vm = new WalletViewModel
            {
                Balance = await _context.Users.AsNoTracking().Where(u => u.UserId == me)
                    .Select(u => u.WalletBalance).FirstOrDefaultAsync(),
                TotalRefunded = await history.Where(t => t.Type == WalletTypes.Refund).SumAsync(t => (decimal?)t.Amount) ?? 0,
                TotalSpent = -(await history.Where(t => t.Type == WalletTypes.Payment).SumAsync(t => (decimal?)t.Amount) ?? 0),
                TotalItems = await history.CountAsync(),
                PageSize = PageSize
            };

            vm.Page = Math.Min(Math.Max(1, page), vm.TotalPages);
            vm.Items = await history
                .OrderByDescending(t => t.CreatedAt).ThenByDescending(t => t.WalletTransactionId)
                .Skip((vm.Page - 1) * PageSize).Take(PageSize)
                .ToListAsync();

            return View(vm);
        }
    }
}
