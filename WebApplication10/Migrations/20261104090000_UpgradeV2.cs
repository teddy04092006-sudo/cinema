using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WebApplication10.Migrations
{
    /// <summary>
    /// Nâng cấp V2: khóa tài khoản, thông tin chi tiết phim, đơn POS + hạn thanh toán + giảm giá,
    /// soát vé, F&amp;B, ca làm việc, yêu cầu đổi/trả vé, và chỉ mục chống giữ trùng ghế.
    /// Chỉ THÊM cột/bảng nên dữ liệu cũ được giữ nguyên.
    /// </summary>
    /// <inheritdoc />
    public partial class UpgradeV2 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // ---- USER
            migrationBuilder.AddColumn<bool>(
                name: "IsActive", table: "USER", type: "bit", nullable: false, defaultValue: true);

            // ---- MOVIE
            migrationBuilder.AddColumn<string>(
                name: "Cast", table: "MOVIE", type: "nvarchar(300)", maxLength: 300, nullable: true);
            migrationBuilder.AddColumn<string>(
                name: "Director", table: "MOVIE", type: "nvarchar(100)", maxLength: 100, nullable: true);
            migrationBuilder.AddColumn<int>(
                name: "DurationMinutes", table: "MOVIE", type: "int", nullable: false, defaultValue: 120);
            migrationBuilder.AddColumn<bool>(
                name: "IsActive", table: "MOVIE", type: "bit", nullable: false, defaultValue: true);
            migrationBuilder.AddColumn<string>(
                name: "TrailerUrl", table: "MOVIE", type: "nvarchar(300)", maxLength: 300, nullable: true);

            // ---- TICKET
            migrationBuilder.AddColumn<DateTime>(
                name: "UsedAt", table: "TICKET", type: "datetime2", nullable: true);
            migrationBuilder.AddColumn<int>(
                name: "VerifiedByUserId", table: "TICKET", type: "int", nullable: true);

            // ---- SHIFT (phải có trước khi BOOKING tham chiếu)
            migrationBuilder.CreateTable(
                name: "SHIFT",
                columns: table => new
                {
                    ShiftID = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CashSales = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    ClosedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CountedCash = table.Column<decimal>(type: "decimal(18,2)", nullable: true),
                    Difference = table.Column<decimal>(type: "decimal(18,2)", nullable: true),
                    ExpectedCash = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    Note = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    OpenedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    OpeningCash = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    OrderCount = table.Column<int>(type: "int", nullable: false),
                    StaffID = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    TicketCount = table.Column<int>(type: "int", nullable: false),
                    TransferSales = table.Column<decimal>(type: "decimal(18,2)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SHIFT", x => x.ShiftID);
                    table.ForeignKey(
                        name: "FK_SHIFT_STAFF",
                        column: x => x.StaffID,
                        principalTable: "USER",
                        principalColumn: "UserID");
                });

            // ---- FNB_ITEM
            migrationBuilder.CreateTable(
                name: "FNB_ITEM",
                columns: table => new
                {
                    FnbItemID = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Category = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Price = table.Column<decimal>(type: "decimal(18,2)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FNB_ITEM", x => x.FnbItemID);
                });

            // ---- BOOKING
            migrationBuilder.AddColumn<string>(
                name: "Channel", table: "BOOKING", type: "nvarchar(20)", maxLength: 20, nullable: false, defaultValue: "Online");
            migrationBuilder.AddColumn<string>(
                name: "ContactEmail", table: "BOOKING", type: "nvarchar(150)", maxLength: 150, nullable: true);
            migrationBuilder.AddColumn<decimal>(
                name: "DiscountAmount", table: "BOOKING", type: "decimal(18,2)", nullable: false, defaultValue: 0m);
            migrationBuilder.AddColumn<DateTime>(
                name: "ExpiresAt", table: "BOOKING", type: "datetime2", nullable: true);
            migrationBuilder.AddColumn<int>(
                name: "ShiftID", table: "BOOKING", type: "int", nullable: true);
            migrationBuilder.AddColumn<int>(
                name: "StaffID", table: "BOOKING", type: "int", nullable: true);

            // Đơn Pending cũ chưa có hạn: cho hết hạn ngay để bộ dọn nền nhả ghế đang bị giữ oan
            migrationBuilder.Sql(
                "UPDATE [BOOKING] SET [ExpiresAt] = DATEADD(MINUTE, 5, [BookingDate]) " +
                "WHERE [BookingStatus] = N'Pending' AND [ExpiresAt] IS NULL");

            // Khóa ghế cũ: hết hạn những khóa quá giờ, và nếu một ghế còn nhiều khóa 'Locked' thì chỉ giữ khóa mới nhất,
            // nếu không chỉ mục duy nhất bên dưới sẽ không tạo được.
            migrationBuilder.Sql(
                "UPDATE [SEAT_LOCK] SET [LockStatus] = N'Expired' " +
                "WHERE [LockStatus] = N'Locked' AND [ExpiresAt] <= GETDATE()");
            migrationBuilder.Sql(
                "WITH d AS (SELECT [SeatLockID], ROW_NUMBER() OVER (PARTITION BY [ShowtimeID], [SeatID] " +
                "ORDER BY [LockedAt] DESC, [SeatLockID] DESC) AS rn FROM [SEAT_LOCK] WHERE [LockStatus] = N'Locked') " +
                "UPDATE [SEAT_LOCK] SET [LockStatus] = N'Released' WHERE [SeatLockID] IN (SELECT [SeatLockID] FROM d WHERE rn > 1)");

            // ---- ORDER_ITEM
            migrationBuilder.CreateTable(
                name: "ORDER_ITEM",
                columns: table => new
                {
                    OrderItemID = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    BookingID = table.Column<int>(type: "int", nullable: false),
                    FnbItemID = table.Column<int>(type: "int", nullable: false),
                    Quantity = table.Column<int>(type: "int", nullable: false),
                    UnitPrice = table.Column<decimal>(type: "decimal(18,2)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ORDER_ITEM", x => x.OrderItemID);
                    table.ForeignKey(
                        name: "FK_ORDER_ITEM_BOOKING",
                        column: x => x.BookingID,
                        principalTable: "BOOKING",
                        principalColumn: "BookingID");
                    table.ForeignKey(
                        name: "FK_ORDER_ITEM_FNB",
                        column: x => x.FnbItemID,
                        principalTable: "FNB_ITEM",
                        principalColumn: "FnbItemID");
                });

            // ---- TICKET_CHANGE_REQUEST
            migrationBuilder.CreateTable(
                name: "TICKET_CHANGE_REQUEST",
                columns: table => new
                {
                    RequestID = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    BookingID = table.Column<int>(type: "int", nullable: false),
                    NewShowtimeID = table.Column<int>(type: "int", nullable: true),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    RefundAmount = table.Column<decimal>(type: "decimal(18,2)", nullable: true),
                    RequestedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    RequestedByID = table.Column<int>(type: "int", nullable: false),
                    RequestType = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    ReviewNote = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ReviewedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ReviewedByID = table.Column<int>(type: "int", nullable: true),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TICKET_CHANGE_REQUEST", x => x.RequestID);
                    table.ForeignKey(
                        name: "FK_TCR_BOOKING",
                        column: x => x.BookingID,
                        principalTable: "BOOKING",
                        principalColumn: "BookingID");
                    table.ForeignKey(
                        name: "FK_TCR_NEW_SHOWTIME",
                        column: x => x.NewShowtimeID,
                        principalTable: "SHOWTIME",
                        principalColumn: "ShowtimeID");
                    table.ForeignKey(
                        name: "FK_TCR_REQUESTED_BY",
                        column: x => x.RequestedByID,
                        principalTable: "USER",
                        principalColumn: "UserID");
                    table.ForeignKey(
                        name: "FK_TCR_REVIEWED_BY",
                        column: x => x.ReviewedByID,
                        principalTable: "USER",
                        principalColumn: "UserID");
                });

            // ---- Chỉ mục
            migrationBuilder.CreateIndex(name: "IX_BOOKING_ShiftID", table: "BOOKING", column: "ShiftID");
            migrationBuilder.CreateIndex(name: "IX_BOOKING_StaffID", table: "BOOKING", column: "StaffID");
            migrationBuilder.CreateIndex(name: "IX_ORDER_ITEM_BookingID", table: "ORDER_ITEM", column: "BookingID");
            migrationBuilder.CreateIndex(name: "IX_ORDER_ITEM_FnbItemID", table: "ORDER_ITEM", column: "FnbItemID");
            migrationBuilder.CreateIndex(name: "IX_SHIFT_StaffID", table: "SHIFT", column: "StaffID");
            migrationBuilder.CreateIndex(name: "IX_TICKET_CHANGE_REQUEST_BookingID", table: "TICKET_CHANGE_REQUEST", column: "BookingID");
            migrationBuilder.CreateIndex(name: "IX_TICKET_CHANGE_REQUEST_NewShowtimeID", table: "TICKET_CHANGE_REQUEST", column: "NewShowtimeID");
            migrationBuilder.CreateIndex(name: "IX_TICKET_CHANGE_REQUEST_RequestedByID", table: "TICKET_CHANGE_REQUEST", column: "RequestedByID");
            migrationBuilder.CreateIndex(name: "IX_TICKET_CHANGE_REQUEST_ReviewedByID", table: "TICKET_CHANGE_REQUEST", column: "ReviewedByID");
            migrationBuilder.CreateIndex(
                name: "UX_SEAT_LOCK_ACTIVE",
                table: "SEAT_LOCK",
                columns: new[] { "ShowtimeID", "SeatID" },
                unique: true,
                filter: "[LockStatus] = 'Locked'");

            // ---- Khóa ngoại của BOOKING
            migrationBuilder.AddForeignKey(
                name: "FK_BOOKING_SHIFT",
                table: "BOOKING",
                column: "ShiftID",
                principalTable: "SHIFT",
                principalColumn: "ShiftID");
            migrationBuilder.AddForeignKey(
                name: "FK_BOOKING_STAFF",
                table: "BOOKING",
                column: "StaffID",
                principalTable: "USER",
                principalColumn: "UserID");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(name: "FK_BOOKING_SHIFT", table: "BOOKING");
            migrationBuilder.DropForeignKey(name: "FK_BOOKING_STAFF", table: "BOOKING");

            migrationBuilder.DropTable(name: "ORDER_ITEM");
            migrationBuilder.DropTable(name: "TICKET_CHANGE_REQUEST");
            migrationBuilder.DropTable(name: "FNB_ITEM");
            migrationBuilder.DropTable(name: "SHIFT");

            migrationBuilder.DropIndex(name: "UX_SEAT_LOCK_ACTIVE", table: "SEAT_LOCK");
            migrationBuilder.DropIndex(name: "IX_BOOKING_ShiftID", table: "BOOKING");
            migrationBuilder.DropIndex(name: "IX_BOOKING_StaffID", table: "BOOKING");

            migrationBuilder.DropColumn(name: "Channel", table: "BOOKING");
            migrationBuilder.DropColumn(name: "ContactEmail", table: "BOOKING");
            migrationBuilder.DropColumn(name: "DiscountAmount", table: "BOOKING");
            migrationBuilder.DropColumn(name: "ExpiresAt", table: "BOOKING");
            migrationBuilder.DropColumn(name: "ShiftID", table: "BOOKING");
            migrationBuilder.DropColumn(name: "StaffID", table: "BOOKING");

            migrationBuilder.DropColumn(name: "UsedAt", table: "TICKET");
            migrationBuilder.DropColumn(name: "VerifiedByUserId", table: "TICKET");

            migrationBuilder.DropColumn(name: "Cast", table: "MOVIE");
            migrationBuilder.DropColumn(name: "Director", table: "MOVIE");
            migrationBuilder.DropColumn(name: "DurationMinutes", table: "MOVIE");
            migrationBuilder.DropColumn(name: "IsActive", table: "MOVIE");
            migrationBuilder.DropColumn(name: "TrailerUrl", table: "MOVIE");

            migrationBuilder.DropColumn(name: "IsActive", table: "USER");
        }
    }
}
