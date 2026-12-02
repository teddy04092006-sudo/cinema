using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using WebApplication10.Controllers.Api;
using WebApplication10.Data;
using WebApplication10.Infrastructure;
using WebApplication10.Models;
using WebApplication10.Services;

// Hiển thị tiền và ngày theo định dạng Việt Nam (90.000 đ, dd/MM/yyyy)
var vi = new CultureInfo("vi-VN");
CultureInfo.DefaultThreadCurrentCulture = vi;
CultureInfo.DefaultThreadCurrentUICulture = vi;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews();
builder.Services.AddDbContext<CinemaTicketContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection"))
        // Snapshot được cập nhật tay cho migration UpgradeV2; nếu còn lệch nhỏ thì không chặn khởi động.
        // Kiểm tra bằng: dotnet ef migrations has-pending-model-changes
        .ConfigureWarnings(w => w.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.RelationalEventId.PendingModelChangesWarning)));

// Cấu hình đọc từ appsettings.json
builder.Services.Configure<BankOptions>(builder.Configuration.GetSection("Payment:Bank"));
builder.Services.Configure<EmailOptions>(builder.Configuration.GetSection("Email"));
builder.Services.Configure<TicketApiOptions>(builder.Configuration.GetSection("TicketApi"));

// AJAX gửi token chống CSRF qua header này (xem wwwroot/js/seatpicker.js)
builder.Services.AddAntiforgery(o => o.HeaderName = "RequestVerificationToken");

// Đăng nhập bằng cookie + phân quyền theo 4 vai trò (Admin, Manager, Staff, Customer)
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login";
        options.AccessDeniedPath = "/Account/AccessDenied";
        options.Cookie.Name = "aov.auth";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.ExpireTimeSpan = TimeSpan.FromHours(8);
        options.SlidingExpiration = true;
        options.Events = new CookieAuthenticationEvents
        {
            // Gọi API mà chưa đăng nhập/không đủ quyền thì trả 401/403 (JSON), không chuyển hướng sang trang đăng nhập
            OnRedirectToLogin = ctx =>
            {
                if (ctx.Request.Path.StartsWithSegments("/api")) ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
                else ctx.Response.Redirect(ctx.RedirectUri);
                return Task.CompletedTask;
            },
            OnRedirectToAccessDenied = ctx =>
            {
                if (ctx.Request.Path.StartsWithSegments("/api")) ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
                else ctx.Response.Redirect(ctx.RedirectUri);
                return Task.CompletedTask;
            },
            // Mỗi request kiểm tra lại tài khoản: bị khóa hoặc đổi vai trò thì cookie cũ mất hiệu lực ngay
            OnValidatePrincipal = async ctx =>
            {
                var idText = ctx.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
                var role = ctx.Principal?.FindFirstValue(ClaimTypes.Role);
                if (!int.TryParse(idText, out var userId))
                {
                    ctx.RejectPrincipal();
                    await ctx.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                    return;
                }

                var db = ctx.HttpContext.RequestServices.GetRequiredService<CinemaTicketContext>();
                var state = await db.Users.AsNoTracking()
                    .Where(u => u.UserId == userId)
                    .Select(u => new { u.IsActive, RoleName = u.Role.RoleName })
                    .FirstOrDefaultAsync();
                if (state == null || !state.IsActive || state.RoleName != role)
                {
                    ctx.RejectPrincipal();
                    await ctx.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                }
            }
        };
    });
builder.Services.AddAuthorization();

// Dịch vụ nghiệp vụ
builder.Services.AddScoped<SeatLockService>();
builder.Services.AddScoped<OrderService>();
builder.Services.AddScoped<ChangeRequestService>();
builder.Services.AddScoped<ShiftService>();
builder.Services.AddScoped<TicketVerifier>();
builder.Services.AddScoped<ReportService>();
builder.Services.AddScoped<PaymentQrService>();
builder.Services.AddScoped<TicketMailer>();
builder.Services.AddSingleton<EmailQueue>();

// Tác vụ nền: dọn đơn/khóa ghế hết hạn mỗi 30 giây, gửi email vé
builder.Services.AddHostedService<PendingOrderCleaner>();
builder.Services.AddHostedService<EmailWorker>();

var app = builder.Build();

// Tự tạo database theo Migration và nạp dữ liệu mẫu (chỉ nạp khi DB còn trống)
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<CinemaTicketContext>();
    db.Database.Migrate();
    DbSeeder.Seed(db);
    DbSeeder.SyncBranding(db); // đổi tên rạp cũ sang AOV Cinemas
    DbSeeder.SyncMovies(db); // bổ sung phim mới cho DB đã có dữ liệu
    DbSeeder.SyncPosters(db); // đổi ảnh mẫu cũ của phim đã có sang poster mới
    DbSeeder.SyncV2(db); // 4 vai trò, tài khoản mẫu, F&B, thông tin chi tiết phim
    DbSeeder.SyncLedger(db); // ghi sổ doanh thu cho các đơn/khoản hoàn có từ trước khi có sổ
    ShowtimeRefresher.EnsureUpcoming(db); // luôn có suất chiếu cho 7 ngày tới
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseStatusCodePagesWithReExecute("/Home/Error", "?code={0}");
app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.Run();
