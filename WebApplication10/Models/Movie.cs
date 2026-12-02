using System;
using System.Collections.Generic;

namespace WebApplication10.Models;

public partial class Movie
{
    public int MovieId { get; set; }

    public string Title { get; set; } = null!;

    public string? Description { get; set; }

    public string Genre { get; set; } = null!;

    public string? Poster { get; set; }

    public DateOnly ReleaseDate { get; set; }

    public string Language { get; set; } = null!;

    public string AgeRating { get; set; } = null!;

    /// <summary>Thời lượng phim (phút), dùng để tính giờ kết thúc suất chiếu.</summary>
    public int DurationMinutes { get; set; } = 120;

    public string? Director { get; set; }

    public string? Cast { get; set; }

    public string? TrailerUrl { get; set; }

    /// <summary>false = ẩn khỏi website (xóa mềm, vì phim đã có suất chiếu/đơn vé thì không xóa cứng được).</summary>
    public bool IsActive { get; set; } = true;

    public virtual ICollection<Showtime> Showtimes { get; set; } = new List<Showtime>();
}
