using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WebApplication10.Infrastructure;
using WebApplication10.Models;

namespace WebApplication10.Controllers
{
    [Authorize(Roles = AppRoles.ManagerUp)]
    [Route("admin/movies")]
    public class AdminMoviesController : Controller
    {
        private const long MaxPosterBytes = 5 * 1024 * 1024;
        private const string UploadFolder = "posters/uploads/";

        private readonly CinemaTicketContext _context;
        private readonly IWebHostEnvironment _env;

        public AdminMoviesController(CinemaTicketContext context, IWebHostEnvironment env)
        {
            _context = context;
            _env = env;
        }

        [HttpGet("")]
        public async Task<IActionResult> Index(string? q)
        {
            var query = _context.Movies.AsNoTracking().AsQueryable();
            if (!string.IsNullOrWhiteSpace(q))
            {
                var key = q.Trim();
                query = query.Where(m => m.Title.Contains(key) || m.Genre.Contains(key));
            }
            ViewBag.Q = q;
            return View(await query.OrderByDescending(m => m.ReleaseDate).ThenBy(m => m.Title).ToListAsync());
        }

        [HttpGet("create")]
        public IActionResult Create() => View("Edit", new MovieForm { ReleaseDate = DateOnly.FromDateTime(DateTime.Today) });

        [HttpPost("create"), ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(MovieForm form)
        {
            if (!ModelState.IsValid) return View("Edit", form);
            var up = await SavePosterAsync(form.PosterFile);
            if (up.Error != null)
            {
                ModelState.AddModelError(nameof(MovieForm.PosterFile), up.Error);
                return View("Edit", form);
            }
            if (up.Relative != null) form.Poster = up.Relative;
            var movie = new Movie();
            Apply(movie, form);
            _context.Movies.Add(movie);
            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = "Đã thêm phim \"" + movie.Title + "\".";
            return RedirectToAction(nameof(Index));
        }

        [HttpGet("{id:int}/edit")]
        public async Task<IActionResult> Edit(int id)
        {
            var m = await _context.Movies.AsNoTracking().FirstOrDefaultAsync(x => x.MovieId == id);
            if (m == null) return NotFound();
            return View(new MovieForm
            {
                MovieId = m.MovieId, Title = m.Title, Description = m.Description, Genre = m.Genre, Poster = m.Poster,
                ReleaseDate = m.ReleaseDate, Language = m.Language, AgeRating = m.AgeRating, DurationMinutes = m.DurationMinutes,
                Director = m.Director, Cast = m.Cast, TrailerUrl = m.TrailerUrl, IsActive = m.IsActive
            });
        }

        [HttpPost("{id:int}/edit"), ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, MovieForm form)
        {
            var movie = await _context.Movies.FirstOrDefaultAsync(x => x.MovieId == id);
            if (movie == null) return NotFound();
            form.MovieId = id;
            if (!ModelState.IsValid) return View(form);
            var up = await SavePosterAsync(form.PosterFile);
            if (up.Error != null)
            {
                ModelState.AddModelError(nameof(MovieForm.PosterFile), up.Error);
                return View(form);
            }
            var oldPoster = movie.Poster;
            if (up.Relative != null) form.Poster = up.Relative;
            Apply(movie, form);
            await _context.SaveChangesAsync();
            if (up.Relative != null && oldPoster != up.Relative) DeleteUploadedPoster(oldPoster);
            TempData["SuccessMessage"] = "Đã cập nhật phim \"" + movie.Title + "\".";
            return RedirectToAction(nameof(Index));
        }

        // Phim đã có suất chiếu thì chỉ ẩn (xóa mềm) để không làm hỏng lịch sử vé
        [HttpPost("{id:int}/delete"), ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var movie = await _context.Movies.FirstOrDefaultAsync(x => x.MovieId == id);
            if (movie == null) return NotFound();

            if (await _context.Showtimes.AnyAsync(s => s.MovieId == id))
            {
                movie.IsActive = false;
                await _context.SaveChangesAsync();
                TempData["SuccessMessage"] = "Phim đã có suất chiếu nên chỉ được ẩn khỏi website, không xóa hẳn.";
            }
            else
            {
                _context.Movies.Remove(movie);
                await _context.SaveChangesAsync();
                TempData["SuccessMessage"] = "Đã xóa phim.";
            }
            return RedirectToAction(nameof(Index));
        }

        /// <summary>Lưu ảnh tải lên vào wwwroot/images/posters/uploads. Trả về đường dẫn tương đối để lưu vào cột Poster.</summary>
        private async Task<(string? Relative, string? Error)> SavePosterAsync(IFormFile? file)
        {
            if (file == null || file.Length == 0) return (null, null);
            if (file.Length > MaxPosterBytes) return (null, "Ảnh poster tối đa 5 MB.");

            var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
            if (ext != ".jpg" && ext != ".jpeg" && ext != ".png" && ext != ".webp" && ext != ".gif")
                return (null, "Chỉ nhận ảnh JPG, PNG, WEBP hoặc GIF.");

            // Kiểm tra nội dung thật của tệp, không chỉ tin vào đuôi tên
            var head = new byte[12];
            int read;
            await using (var s = file.OpenReadStream())
                read = await s.ReadAsync(head, 0, head.Length);
            if (read < 12 || !LooksLikeImage(head)) return (null, "Tệp không phải ảnh hợp lệ.");

            var dir = Path.Combine(_env.WebRootPath, "images", "posters", "uploads");
            Directory.CreateDirectory(dir);
            var name = Guid.NewGuid().ToString("N") + ext;
            await using (var fs = new FileStream(Path.Combine(dir, name), FileMode.Create))
                await file.CopyToAsync(fs);
            return (UploadFolder + name, null);
        }

        private static bool LooksLikeImage(byte[] h) =>
            (h[0] == 0xFF && h[1] == 0xD8 && h[2] == 0xFF) ||                                   // JPEG
            (h[0] == 0x89 && h[1] == 0x50 && h[2] == 0x4E && h[3] == 0x47) ||                   // PNG
            (h[0] == 0x47 && h[1] == 0x49 && h[2] == 0x46 && h[3] == 0x38) ||                   // GIF
            (h[0] == 0x52 && h[1] == 0x49 && h[2] == 0x46 && h[3] == 0x46
                && h[8] == 0x57 && h[9] == 0x45 && h[10] == 0x42 && h[11] == 0x50);             // WEBP

        // Chỉ xóa ảnh do chính chức năng tải lên tạo ra, không đụng tới poster mẫu có sẵn
        private void DeleteUploadedPoster(string? poster)
        {
            if (string.IsNullOrEmpty(poster) || !poster.StartsWith(UploadFolder) || poster.Contains("..")) return;
            try
            {
                var full = Path.Combine(_env.WebRootPath, "images", poster.Replace('/', Path.DirectorySeparatorChar));
                if (System.IO.File.Exists(full)) System.IO.File.Delete(full);
            }
            catch { /* không xóa được thì bỏ qua, không ảnh hưởng nghiệp vụ */ }
        }

        private static void Apply(Movie m, MovieForm f)
        {
            m.Title = f.Title.Trim();
            m.Description = string.IsNullOrWhiteSpace(f.Description) ? null : f.Description.Trim();
            m.Genre = f.Genre.Trim();
            m.Poster = string.IsNullOrWhiteSpace(f.Poster) ? null : f.Poster.Trim();
            m.ReleaseDate = f.ReleaseDate!.Value;
            m.Language = f.Language.Trim();
            m.AgeRating = f.AgeRating.Trim();
            m.DurationMinutes = f.DurationMinutes;
            m.Director = string.IsNullOrWhiteSpace(f.Director) ? null : f.Director.Trim();
            m.Cast = string.IsNullOrWhiteSpace(f.Cast) ? null : f.Cast.Trim();
            m.TrailerUrl = string.IsNullOrWhiteSpace(f.TrailerUrl) ? null : f.TrailerUrl.Trim();
            m.IsActive = f.IsActive;
        }
    }
}
