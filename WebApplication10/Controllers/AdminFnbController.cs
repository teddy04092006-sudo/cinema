using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WebApplication10.Infrastructure;
using WebApplication10.Models;

namespace WebApplication10.Controllers
{
    [Authorize(Roles = AppRoles.ManagerUp)]
    [Route("admin/fnb")]
    public class AdminFnbController : Controller
    {
        public static readonly string[] Categories = { "Combo", "Bắp", "Nước", "Snack" };

        private readonly CinemaTicketContext _context;

        public AdminFnbController(CinemaTicketContext context)
        {
            _context = context;
        }

        [HttpGet("")]
        public async Task<IActionResult> Index() =>
            View(await _context.FnbItems.AsNoTracking().OrderBy(f => f.Category).ThenBy(f => f.Price).ToListAsync());

        [HttpGet("create")]
        public IActionResult Create() => View("Edit", new FnbForm());

        [HttpPost("create"), ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(FnbForm form)
        {
            Validate(form);
            if (!ModelState.IsValid) return View("Edit", form);
            var item = new FnbItem();
            Apply(item, form);
            _context.FnbItems.Add(item);
            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = "Đã thêm món \"" + item.Name + "\".";
            return RedirectToAction(nameof(Index));
        }

        [HttpGet("{id:int}/edit")]
        public async Task<IActionResult> Edit(int id)
        {
            var f = await _context.FnbItems.AsNoTracking().FirstOrDefaultAsync(x => x.FnbItemId == id);
            if (f == null) return NotFound();
            return View(new FnbForm { FnbItemId = f.FnbItemId, Name = f.Name, Description = f.Description, Category = f.Category, Price = f.Price, IsActive = f.IsActive });
        }

        [HttpPost("{id:int}/edit"), ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, FnbForm form)
        {
            var item = await _context.FnbItems.FirstOrDefaultAsync(x => x.FnbItemId == id);
            if (item == null) return NotFound();
            form.FnbItemId = id;
            Validate(form);
            if (!ModelState.IsValid) return View(form);
            Apply(item, form);
            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = "Đã cập nhật món \"" + item.Name + "\".";
            return RedirectToAction(nameof(Index));
        }

        // Món đã từng được bán thì chỉ ngừng bán, giữ lại để lịch sử đơn không mất dữ liệu
        [HttpPost("{id:int}/delete"), ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var item = await _context.FnbItems.FirstOrDefaultAsync(x => x.FnbItemId == id);
            if (item == null) return NotFound();

            if (await _context.OrderItems.AnyAsync(o => o.FnbItemId == id))
            {
                item.IsActive = false;
                TempData["SuccessMessage"] = "Món đã từng được bán nên chỉ được ngừng bán, không xóa hẳn.";
            }
            else
            {
                _context.FnbItems.Remove(item);
                TempData["SuccessMessage"] = "Đã xóa món.";
            }
            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }

        private void Validate(FnbForm f)
        {
            if (!Categories.Contains(f.Category))
                ModelState.AddModelError(nameof(f.Category), "Nhóm món không hợp lệ.");
        }

        private static void Apply(FnbItem item, FnbForm f)
        {
            item.Name = f.Name.Trim();
            item.Description = string.IsNullOrWhiteSpace(f.Description) ? null : f.Description.Trim();
            item.Category = f.Category;
            item.Price = f.Price;
            item.IsActive = f.IsActive;
        }
    }
}
