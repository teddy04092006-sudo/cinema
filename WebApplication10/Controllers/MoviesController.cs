using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WebApplication10.Infrastructure;
using WebApplication10.Models;

namespace WebApplication10.Controllers
{
    /// <summary>Trang chi tiết phim: thông tin phim, trailer và lịch chiếu theo ngày.</summary>
    public class MoviesController : Controller
    {
        private readonly CinemaTicketContext _context;

        public MoviesController(CinemaTicketContext context)
        {
            _context = context;
        }

        public async Task<IActionResult> Details(int id, DateTime? date)
        {
            var movie = await _context.Movies.AsNoTracking().FirstOrDefaultAsync(m => m.MovieId == id && m.IsActive);
            if (movie == null) return NotFound();

            var selected = (date ?? DateTime.Today).Date;
            if (selected < DateTime.Today) selected = DateTime.Today;
            var next = selected.AddDays(1);

            var showtimes = await _context.Showtimes.AsNoTracking()
                .Include(s => s.Room).ThenInclude(r => r.Cinema)
                .Where(s => s.MovieId == id && s.StartTime >= selected && s.StartTime < next)
                .OrderBy(s => s.StartTime)
                .ToListAsync();

            // Số ghế còn trống của từng suất (đã tính cả ghế đang được giữ)
            var now = DateTime.Now;
            var ids = showtimes.Select(s => s.ShowtimeId).ToList();
            var occupied = (await _context.BookingDetails.Occupying(now)
                    .Where(d => ids.Contains(d.Booking.ShowtimeId))
                    .GroupBy(d => d.Booking.ShowtimeId)
                    .Select(g => new { ShowtimeId = g.Key, Count = g.Count() })
                    .ToListAsync())
                .ToDictionary(x => x.ShowtimeId, x => x.Count);
            var held = (await _context.SeatLocks
                    .Where(l => ids.Contains(l.ShowtimeId) && l.LockStatus == LockStatuses.Locked && l.ExpiresAt > now)
                    .GroupBy(l => l.ShowtimeId)
                    .Select(g => new { ShowtimeId = g.Key, Count = g.Count() })
                    .ToListAsync())
                .ToDictionary(x => x.ShowtimeId, x => x.Count);

            ViewBag.FreeSeats = showtimes.ToDictionary(
                s => s.ShowtimeId,
                s => Math.Max(0, s.Room.Capacity - occupied.GetValueOrDefault(s.ShowtimeId) - held.GetValueOrDefault(s.ShowtimeId)));
            ViewBag.Movie = movie;
            ViewBag.SelectedDate = selected;
            return View(showtimes);
        }
    }
}
