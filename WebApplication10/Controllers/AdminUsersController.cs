using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using WebApplication10.Infrastructure;
using WebApplication10.Models;

namespace WebApplication10.Controllers
{
    /// <summary>Quản lý người dùng và phân quyền: tạo nhân viên/quản lý, đổi vai trò, khóa/mở khóa, đặt lại mật khẩu. Chỉ Admin.</summary>
    [Authorize(Roles = AppRoles.Admin)]
    [Route("admin/users")]
    public class AdminUsersController : Controller
    {
        private readonly CinemaTicketContext _context;
        private readonly PasswordHasher<User> _hasher = new();

        public AdminUsersController(CinemaTicketContext context)
        {
            _context = context;
        }

        [HttpGet("")]
        public async Task<IActionResult> Index(string? q, string? role)
        {
            var query = _context.Users.AsNoTracking().Include(u => u.Role)
                .Where(u => u.Email != PosController.WalkInEmail);   // ẩn tài khoản hệ thống "khách tại quầy"
            if (!string.IsNullOrWhiteSpace(role)) query = query.Where(u => u.Role.RoleName == role);
            if (!string.IsNullOrWhiteSpace(q))
            {
                var key = q.Trim();
                query = query.Where(u => u.FullName.Contains(key) || u.Email.Contains(key) || u.Phone.Contains(key));
            }
            ViewBag.Q = q;
            ViewBag.Role = role;
            ViewBag.Me = User.GetUserId();
            return View(await query.OrderBy(u => u.Role.RoleId).ThenBy(u => u.FullName).Take(300).ToListAsync());
        }

        [HttpGet("create")]
        public async Task<IActionResult> Create()
        {
            await FillRoles();
            return View("Edit", new UserForm());
        }

        [HttpPost("create"), ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(UserForm form)
        {
            await FillRoles();
            if (string.IsNullOrEmpty(form.Password) || form.Password.Length < 6)
                ModelState.AddModelError(nameof(form.Password), "Mật khẩu phải từ 6 ký tự trở lên.");
            await ValidateUnique(form);
            if (!ModelState.IsValid) return View("Edit", form);

            var user = new User
            {
                FullName = form.FullName.Trim(),
                Email = form.Email.Trim(),
                Phone = form.Phone.Trim(),
                Address = form.Address.Trim(),
                RoleId = form.RoleId,
                IsActive = form.IsActive,
                Password = ""
            };
            user.Password = _hasher.HashPassword(user, form.Password!);
            _context.Users.Add(user);
            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = "Đã tạo tài khoản " + user.Email + ".";
            return RedirectToAction(nameof(Index));
        }

        [HttpGet("{id:int}/edit")]
        public async Task<IActionResult> Edit(int id)
        {
            var u = await _context.Users.AsNoTracking().FirstOrDefaultAsync(x => x.UserId == id);
            if (u == null) return NotFound();
            await FillRoles();
            ViewBag.IsMe = id == User.GetUserId();
            return View(new UserForm
            {
                UserId = u.UserId, FullName = u.FullName, Email = u.Email, Phone = u.Phone,
                Address = u.Address, RoleId = u.RoleId, IsActive = u.IsActive
            });
        }

        [HttpPost("{id:int}/edit"), ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, UserForm form)
        {
            var user = await _context.Users.Include(u => u.Role).FirstOrDefaultAsync(x => x.UserId == id);
            if (user == null) return NotFound();
            form.UserId = id;
            await FillRoles();
            var isMe = id == User.GetUserId();
            ViewBag.IsMe = isMe;

            if (!string.IsNullOrEmpty(form.Password) && form.Password.Length < 6)
                ModelState.AddModelError(nameof(form.Password), "Mật khẩu phải từ 6 ký tự trở lên.");
            await ValidateUnique(form);

            // Không cho Admin tự khóa mình hay tự hạ quyền mình, và luôn phải còn ít nhất một Admin đang hoạt động
            var adminRoleId = await _context.Roles.Where(r => r.RoleName == AppRoles.Admin).Select(r => r.RoleId).FirstAsync();
            if (isMe && (!form.IsActive || form.RoleId != user.RoleId))
                ModelState.AddModelError("", "Bạn không thể tự khóa hoặc tự đổi vai trò của chính mình.");
            else if (user.RoleId == adminRoleId && (!form.IsActive || form.RoleId != adminRoleId))
            {
                var otherAdmins = await _context.Users.CountAsync(u => u.RoleId == adminRoleId && u.IsActive && u.UserId != id);
                if (otherAdmins == 0) ModelState.AddModelError("", "Hệ thống phải còn ít nhất một quản trị viên đang hoạt động.");
            }
            if (!ModelState.IsValid) return View(form);

            user.FullName = form.FullName.Trim();
            user.Email = form.Email.Trim();
            user.Phone = form.Phone.Trim();
            user.Address = form.Address.Trim();
            user.RoleId = form.RoleId;
            user.IsActive = form.IsActive;
            if (!string.IsNullOrEmpty(form.Password)) user.Password = _hasher.HashPassword(user, form.Password);

            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = "Đã cập nhật tài khoản " + user.Email + ". Thay đổi vai trò/khóa có hiệu lực ngay ở lần truy cập tiếp theo của họ.";
            return RedirectToAction(nameof(Index));
        }

        private async Task FillRoles()
        {
            ViewBag.Roles = await _context.Roles.AsNoTracking().OrderBy(r => r.RoleId)
                .Select(r => new SelectListItem(r.RoleName + " - " + (r.Description ?? ""), r.RoleId.ToString())).ToListAsync();
        }

        private async Task ValidateUnique(UserForm f)
        {
            var email = f.Email?.Trim();
            var phone = f.Phone?.Trim();
            if (!string.IsNullOrEmpty(email) && await _context.Users.AnyAsync(u => u.Email == email && u.UserId != f.UserId))
                ModelState.AddModelError(nameof(f.Email), "Email này đã được dùng.");
            if (!string.IsNullOrEmpty(phone) && await _context.Users.AnyAsync(u => u.Phone == phone && u.UserId != f.UserId))
                ModelState.AddModelError(nameof(f.Phone), "Số điện thoại này đã được dùng.");
            if (!await _context.Roles.AnyAsync(r => r.RoleId == f.RoleId))
                ModelState.AddModelError(nameof(f.RoleId), "Vai trò không tồn tại.");
        }
    }
}
