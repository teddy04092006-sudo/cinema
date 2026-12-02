using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WebApplication10.Infrastructure;
using WebApplication10.Models;

namespace WebApplication10.Controllers
{
    /// <summary>Quản lý rạp và phòng chiếu (kèm tự sinh sơ đồ ghế). Chỉ Admin.</summary>
    [Authorize(Roles = AppRoles.Admin)]
    [Route("admin/cinemas")]
    public class AdminCinemasController : Controller
    {
        public static readonly string[] RoomTypes = { "2D", "3D", "IMAX" };

        private readonly CinemaTicketContext _context;

        public AdminCinemasController(CinemaTicketContext context)
        {
            _context = context;
        }

        [HttpGet("")]
        public async Task<IActionResult> Index() =>
            View(await _context.Cinemas.AsNoTracking().Include(c => c.CinemaRooms).OrderBy(c => c.CinemaName).ToListAsync());

        // ----- Rạp -----
        [HttpGet("create")]
        public IActionResult Create() => View("EditCinema", new CinemaForm());

        [HttpPost("create"), ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(CinemaForm form)
        {
            await ValidateCinema(form);
            if (!ModelState.IsValid) return View("EditCinema", form);
            _context.Cinemas.Add(new Cinema { CinemaName = form.CinemaName.Trim(), Address = form.Address.Trim(), Phone = form.Phone.Trim() });
            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = "Đã thêm rạp.";
            return RedirectToAction(nameof(Index));
        }

        [HttpGet("{id:int}/edit")]
        public async Task<IActionResult> EditCinema(int id)
        {
            var c = await _context.Cinemas.AsNoTracking().FirstOrDefaultAsync(x => x.CinemaId == id);
            if (c == null) return NotFound();
            return View(new CinemaForm { CinemaId = c.CinemaId, CinemaName = c.CinemaName, Address = c.Address, Phone = c.Phone });
        }

        [HttpPost("{id:int}/edit"), ValidateAntiForgeryToken]
        public async Task<IActionResult> EditCinema(int id, CinemaForm form)
        {
            var c = await _context.Cinemas.FirstOrDefaultAsync(x => x.CinemaId == id);
            if (c == null) return NotFound();
            form.CinemaId = id;
            await ValidateCinema(form);
            if (!ModelState.IsValid) return View(form);
            c.CinemaName = form.CinemaName.Trim();
            c.Address = form.Address.Trim();
            c.Phone = form.Phone.Trim();
            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = "Đã cập nhật rạp.";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost("{id:int}/delete"), ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteCinema(int id)
        {
            var c = await _context.Cinemas.Include(x => x.CinemaRooms).FirstOrDefaultAsync(x => x.CinemaId == id);
            if (c == null) return NotFound();
            if (c.CinemaRooms.Count > 0)
            {
                TempData["Error"] = "Rạp còn phòng chiếu. Hãy xóa các phòng trước.";
                return RedirectToAction(nameof(Index));
            }
            _context.Cinemas.Remove(c);
            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = "Đã xóa rạp.";
            return RedirectToAction(nameof(Index));
        }

        // ----- Phòng chiếu -----
        [HttpGet("{cinemaId:int}/rooms/create")]
        public async Task<IActionResult> CreateRoom(int cinemaId)
        {
            var cinema = await _context.Cinemas.AsNoTracking().FirstOrDefaultAsync(c => c.CinemaId == cinemaId);
            if (cinema == null) return NotFound();
            ViewBag.CinemaName = cinema.CinemaName;
            return View("EditRoom", new RoomForm { CinemaId = cinemaId });
        }

        [HttpPost("{cinemaId:int}/rooms/create"), ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateRoom(int cinemaId, RoomForm form)
        {
            var cinema = await _context.Cinemas.AsNoTracking().FirstOrDefaultAsync(c => c.CinemaId == cinemaId);
            if (cinema == null) return NotFound();
            form.CinemaId = cinemaId;
            ViewBag.CinemaName = cinema.CinemaName;
            await ValidateRoom(form);
            if (!ModelState.IsValid) return View("EditRoom", form);

            var room = new CinemaRoom
            {
                CinemaId = cinemaId,
                RoomName = form.RoomName.Trim(),
                RoomType = form.RoomType,
                Capacity = form.Rows * form.Cols
            };
            // Sinh sơ đồ ghế: hàng cuối là ghế đôi, từ hàng thứ 3 trở đi là VIP, còn lại thường
            for (var r = 0; r < form.Rows; r++)
            {
                var row = ((char)('A' + r)).ToString();
                var type = r == form.Rows - 1 && form.Rows >= 2 ? "Couple" : r >= 2 ? "VIP" : "Standard";
                for (var n = 1; n <= form.Cols; n++)
                    room.Seats.Add(new Seat { RowNumber = row, SeatNumber = row + n, SeatType = type });
            }
            _context.CinemaRooms.Add(room);
            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = $"Đã thêm phòng {room.RoomName} với {room.Capacity} ghế.";
            return RedirectToAction(nameof(Index));
        }

        [HttpGet("rooms/{id:int}/edit")]
        public async Task<IActionResult> EditRoom(int id)
        {
            var r = await _context.CinemaRooms.AsNoTracking().Include(x => x.Cinema).FirstOrDefaultAsync(x => x.RoomId == id);
            if (r == null) return NotFound();
            ViewBag.CinemaName = r.Cinema.CinemaName;
            return View(new RoomForm { RoomId = r.RoomId, CinemaId = r.CinemaId, RoomName = r.RoomName, RoomType = r.RoomType });
        }

        [HttpPost("rooms/{id:int}/edit"), ValidateAntiForgeryToken]
        public async Task<IActionResult> EditRoom(int id, RoomForm form)
        {
            var room = await _context.CinemaRooms.Include(x => x.Cinema).FirstOrDefaultAsync(x => x.RoomId == id);
            if (room == null) return NotFound();
            form.RoomId = id;
            form.CinemaId = room.CinemaId;
            ViewBag.CinemaName = room.Cinema.CinemaName;
            ModelState.Remove(nameof(form.Rows));   // số hàng/ghế chỉ dùng khi tạo mới
            ModelState.Remove(nameof(form.Cols));
            await ValidateRoom(form);
            if (!ModelState.IsValid) return View(form);
            room.RoomName = form.RoomName.Trim();
            room.RoomType = form.RoomType;
            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = "Đã cập nhật phòng chiếu.";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost("rooms/{id:int}/delete"), ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteRoom(int id)
        {
            var room = await _context.CinemaRooms.Include(r => r.Seats).FirstOrDefaultAsync(r => r.RoomId == id);
            if (room == null) return NotFound();
            if (await _context.Showtimes.AnyAsync(s => s.RoomId == id))
            {
                TempData["Error"] = "Phòng đã có suất chiếu nên không thể xóa.";
                return RedirectToAction(nameof(Index));
            }
            _context.Seats.RemoveRange(room.Seats);
            _context.CinemaRooms.Remove(room);
            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = "Đã xóa phòng chiếu.";
            return RedirectToAction(nameof(Index));
        }

        private async Task ValidateCinema(CinemaForm f)
        {
            var name = f.CinemaName?.Trim();
            if (!string.IsNullOrEmpty(name) && await _context.Cinemas.AnyAsync(c => c.CinemaName == name && c.CinemaId != f.CinemaId))
                ModelState.AddModelError(nameof(f.CinemaName), "Tên rạp đã tồn tại.");
        }

        private async Task ValidateRoom(RoomForm f)
        {
            if (!RoomTypes.Contains(f.RoomType))
                ModelState.AddModelError(nameof(f.RoomType), "Loại phòng không hợp lệ.");
            var name = f.RoomName?.Trim();
            if (!string.IsNullOrEmpty(name)
                && await _context.CinemaRooms.AnyAsync(r => r.CinemaId == f.CinemaId && r.RoomName == name && r.RoomId != f.RoomId))
                ModelState.AddModelError(nameof(f.RoomName), "Rạp này đã có phòng cùng tên.");
        }
    }
}
