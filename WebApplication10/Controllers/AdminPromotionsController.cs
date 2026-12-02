using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WebApplication10.Infrastructure;
using WebApplication10.Models;

namespace WebApplication10.Controllers
{
    [Authorize(Roles = AppRoles.ManagerUp)]
    [Route("admin/promotions")]
    public class AdminPromotionsController : Controller
    {
        private readonly CinemaTicketContext _context;

        public AdminPromotionsController(CinemaTicketContext context)
        {
            _context = context;
        }

        [HttpGet("")]
        public async Task<IActionResult> Index() =>
            View(await _context.Promotions.AsNoTracking().OrderByDescending(p => p.EndDate).ThenBy(p => p.PromotionCode).ToListAsync());

        [HttpGet("create")]
        public IActionResult Create()
        {
            var today = DateOnly.FromDateTime(DateTime.Today);
            return View("Edit", new PromotionForm { StartDate = today, EndDate = today.AddMonths(1) });
        }

        [HttpPost("create"), ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(PromotionForm form)
        {
            await Validate(form);
            if (!ModelState.IsValid) return View("Edit", form);

            var promo = new Promotion();
            Apply(promo, form);
            _context.Promotions.Add(promo);
            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = "Đã thêm mã " + promo.PromotionCode + ".";
            return RedirectToAction(nameof(Index));
        }

        [HttpGet("{id:int}/edit")]
        public async Task<IActionResult> Edit(int id)
        {
            var p = await _context.Promotions.AsNoTracking().FirstOrDefaultAsync(x => x.PromotionId == id);
            if (p == null) return NotFound();
            return View(new PromotionForm
            {
                PromotionId = p.PromotionId, PromotionCode = p.PromotionCode, DiscountType = p.DiscountType, DiscountValue = p.DiscountValue,
                StartDate = p.StartDate, EndDate = p.EndDate, Quantity = p.Quantity, Status = p.Status
            });
        }

        [HttpPost("{id:int}/edit"), ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, PromotionForm form)
        {
            var promo = await _context.Promotions.FirstOrDefaultAsync(x => x.PromotionId == id);
            if (promo == null) return NotFound();
            form.PromotionId = id;
            await Validate(form);
            if (!ModelState.IsValid) return View(form);

            Apply(promo, form);
            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = "Đã cập nhật mã " + promo.PromotionCode + ".";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost("{id:int}/delete"), ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var promo = await _context.Promotions.FirstOrDefaultAsync(x => x.PromotionId == id);
            if (promo == null) return NotFound();

            if (await _context.Bookings.AnyAsync(b => b.PromotionId == id))
            {
                promo.Status = "Inactive";
                await _context.SaveChangesAsync();
                TempData["SuccessMessage"] = "Mã đã được dùng trong đơn hàng nên chỉ được tắt, không xóa hẳn.";
            }
            else
            {
                _context.Promotions.Remove(promo);
                await _context.SaveChangesAsync();
                TempData["SuccessMessage"] = "Đã xóa mã khuyến mãi.";
            }
            return RedirectToAction(nameof(Index));
        }

        private async Task Validate(PromotionForm f)
        {
            if (f.DiscountType != "Percentage" && f.DiscountType != "Fixed")
                ModelState.AddModelError(nameof(f.DiscountType), "Loại giảm giá không hợp lệ.");
            if (f.DiscountType == "Percentage" && f.DiscountValue > 100)
                ModelState.AddModelError(nameof(f.DiscountValue), "Giảm theo phần trăm tối đa 100.");
            if (f.Status != "Active" && f.Status != "Inactive")
                ModelState.AddModelError(nameof(f.Status), "Trạng thái không hợp lệ.");
            if (f.StartDate != null && f.EndDate != null && f.EndDate < f.StartDate)
                ModelState.AddModelError(nameof(f.EndDate), "Ngày kết thúc phải sau ngày bắt đầu.");

            var code = f.PromotionCode?.Trim();
            if (!string.IsNullOrEmpty(code)
                && await _context.Promotions.AnyAsync(p => p.PromotionCode == code && p.PromotionId != f.PromotionId))
                ModelState.AddModelError(nameof(f.PromotionCode), "Mã này đã tồn tại.");
        }

        private static void Apply(Promotion p, PromotionForm f)
        {
            p.PromotionCode = f.PromotionCode.Trim().ToUpperInvariant();
            p.DiscountType = f.DiscountType;
            p.DiscountValue = f.DiscountValue;
            p.StartDate = f.StartDate!.Value;
            p.EndDate = f.EndDate!.Value;
            p.Quantity = f.Quantity;
            p.Status = f.Status;
        }
    }
}
