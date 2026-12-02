using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using WebApplication10.Infrastructure;
using WebApplication10.Models;

namespace WebApplication10.Controllers
{
    [Authorize(Roles = AppRoles.ManagerUp)]
    [Route("admin/showtimes")]
    public class AdminShowtimesController : Controller
    {
        private readonly CinemaTicketContext _context;

        public AdminShowtimesController(CinemaTicketContext context)
        {
            _context = context;
        }

        [HttpGet("")]
        public async Task<IActionResult> Index(DateTime? date, int? movieId)
        {
            var day = (date ?? DateTime.Today).Date;
            var next = day.AddDays(1);

            var query = _context.Showtimes.AsNoTracking()
                .Include(s => s.Movie).Include(s => s.Room).ThenInclude(r => r.Cinema)
                .Where(s => s.StartTime >= day && s.StartTime < next);
            if (movieId != null) query = query.Where(s => s.MovieId == movieId);

            var list = await query.OrderBy(s => s.Room.CinemaId).ThenBy(s => s.RoomId).ThenBy(s => s.StartTime).ToListAsync();

            var ids = list.Select(s => s.ShowtimeId).ToList();
            ViewBag.Sold = (await _context.BookingDetails
                    .Where(d => ids.Contains(d.Booking.ShowtimeId)
                        && (d.Booking.BookingStatus == BookingStatuses.Completed || d.Booking.BookingStatus == BookingStatuses.Pending))
                    .GroupBy(d => d.Booking.ShowtimeId)
                    .Select(g => new { Id = g.Key, Count = g.Count() }).ToListAsync())
                .ToDictionary(x => x.Id, x => x.Count);

            ViewBag.Date = day;
            ViewBag.MovieId = movieId;
            ViewBag.Movies = await MovieItems();
            return View(list);
        }

        [HttpGet("create")]
        public async Task<IActionResult> Create(DateTime? date)
        {
            await FillLists();
            return View("Edit", new ShowtimeForm { StartTime = (date ?? DateTime.Today).Date.AddHours(9).AddMinutes(30) });
        }

        [HttpPost("create"), ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(ShowtimeForm form)
        {
            await FillLists();
            if (!ModelState.IsValid) return View("Edit", form);

            var movie = await _context.Movies.FirstOrDefaultAsync(m => m.MovieId == form.MovieId);
            var room = await _context.CinemaRooms.FirstOrDefaultAsync(r => r.RoomId == form.RoomId);
            if (movie == null || room == null)
            {
                ModelState.AddModelError("", "Phim hoặc phòng chiếu không tồn tại.");
                return View("Edit", form);
            }

            var start = form.StartTime!.Value;
            var end = start.AddMinutes(movie.DurationMinutes + Pricing.CleaningMinutes);
            if (await Overlaps(form.RoomId, start, end, null))
            {
                ModelState.AddModelError("", "Phòng này đã có suất chiếu trùng giờ (đã tính " + Pricing.CleaningMinutes + " phút dọn phòng).");
                return View("Edit", form);
            }

            _context.Showtimes.Add(new Showtime { MovieId = form.MovieId, RoomId = form.RoomId, StartTime = start, EndTime = end, Price = form.Price });
            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = "Đã thêm suất chiếu.";
            return RedirectToAction(nameof(Index), new { date = start.ToString("yyyy-MM-dd") });
        }

        [HttpGet("{id:int}/edit")]
        public async Task<IActionResult> Edit(int id)
        {
            var s = await _context.Showtimes.AsNoTracking().FirstOrDefaultAsync(x => x.ShowtimeId == id);
            if (s == null) return NotFound();
            await FillLists();
            ViewBag.HasBookings = await HasBookings(id);
            return View(new ShowtimeForm { ShowtimeId = s.ShowtimeId, MovieId = s.MovieId, RoomId = s.RoomId, StartTime = s.StartTime, Price = s.Price });
        }

        [HttpPost("{id:int}/edit"), ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, ShowtimeForm form)
        {
            var showtime = await _context.Showtimes.FirstOrDefaultAsync(x => x.ShowtimeId == id);
            if (showtime == null) return NotFound();
            form.ShowtimeId = id;
            await FillLists();
            var hasBookings = await HasBookings(id);
            ViewBag.HasBookings = hasBookings;
            if (!ModelState.IsValid) return View(form);

            var movie = await _context.Movies.FirstOrDefaultAsync(m => m.MovieId == form.MovieId);
            if (movie == null || !await _context.CinemaRooms.AnyAsync(r => r.RoomId == form.RoomId))
            {
                ModelState.AddModelError("", "Phim hoặc phòng chiếu không tồn tại.");
                return View(form);
            }

            var start = form.StartTime!.Value;
            var end = start.AddMinutes(movie.DurationMinutes + Pricing.CleaningMinutes);

            // Suất đã có người đặt: chỉ cho đổi giá, không đổi phim/phòng/giờ vì sẽ làm sai vé đã bán
            if (hasBookings && (form.MovieId != showtime.MovieId || form.RoomId != showtime.RoomId || start != showtime.StartTime))
            {
                ModelState.AddModelError("", "Suất này đã có người đặt vé nên không đổi được phim, phòng hoặc giờ chiếu.");
                return View(form);
            }
            if (await Overlaps(form.RoomId, start, end, id))
            {
                ModelState.AddModelError("", "Phòng này đã có suất chiếu trùng giờ.");
                return View(form);
            }

            showtime.MovieId = form.MovieId;
            showtime.RoomId = form.RoomId;
            showtime.StartTime = start;
            showtime.EndTime = end;
            showtime.Price = form.Price;
            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = "Đã cập nhật suất chiếu.";
            return RedirectToAction(nameof(Index), new { date = start.ToString("yyyy-MM-dd") });
        }

        [HttpPost("{id:int}/delete"), ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var showtime = await _context.Showtimes.FirstOrDefaultAsync(x => x.ShowtimeId == id);
            if (showtime == null) return NotFound();

            if (await HasBookings(id) || await _context.TicketChangeRequests.AnyAsync(r => r.NewShowtimeId == id))
            {
                TempData["Error"] = "Suất chiếu đã có đơn đặt vé hoặc yêu cầu đổi vé liên quan nên không thể xóa.";
                return RedirectToAction(nameof(Index), new { date = showtime.StartTime.ToString("yyyy-MM-dd") });
            }

            await _context.SeatLocks.Where(l => l.ShowtimeId == id).ExecuteDeleteAsync();
            _context.Showtimes.Remove(showtime);
            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = "Đã xóa suất chiếu.";
            return RedirectToAction(nameof(Index), new { date = showtime.StartTime.ToString("yyyy-MM-dd") });
        }

        // ----- helpers -----
        private Task<bool> HasBookings(int showtimeId) => _context.Bookings.AnyAsync(b => b.ShowtimeId == showtimeId);

        private Task<bool> Overlaps(int roomId, DateTime start, DateTime end, int? ignoreId) =>
            _context.Showtimes.AnyAsync(s => s.RoomId == roomId && s.ShowtimeId != ignoreId && s.StartTime < end && s.EndTime > start);

        private async Task<List<SelectListItem>> MovieItems() =>
            await _context.Movies.AsNoTracking().OrderBy(m => m.Title)
                .Select(m => new SelectListItem(m.Title + (m.IsActive ? "" : " (đang ẩn)"), m.MovieId.ToString())).ToListAsync();

        private async Task FillLists()
        {
            ViewBag.Movies = await MovieItems();
            ViewBag.Rooms = await _context.CinemaRooms.AsNoTracking()
                .OrderBy(r => r.Cinema.CinemaName).ThenBy(r => r.RoomName)
                .Select(r => new SelectListItem(r.Cinema.CinemaName + " - " + r.RoomName + " (" + r.RoomType + ")", r.RoomId.ToString()))
                .ToListAsync();
        }
    }
}
