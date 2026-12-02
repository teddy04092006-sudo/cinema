using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WebApplication10.Migrations
{
    /// <summary>
    /// Ví AOV của khách (USER.WalletBalance + WALLET_TRANSACTION) và sổ doanh thu (REVENUE_TRANSACTION),
    /// cùng thông tin hoàn tiền trên TICKET_CHANGE_REQUEST. Chỉ THÊM cột/bảng nên dữ liệu cũ được giữ nguyên.
    /// Doanh thu của các đơn cũ được ghi vào sổ khi ứng dụng khởi động (DbSeeder.SyncLedger).
    /// </summary>
    /// <inheritdoc />
    public partial class AddWalletAndRevenueLedger : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "WalletBalance", table: "USER", type: "decimal(18,2)", nullable: false, defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "RefundMethod", table: "TICKET_CHANGE_REQUEST", type: "nvarchar(20)", maxLength: 20, nullable: true);
            migrationBuilder.AddColumn<string>(
                name: "RefundTransactionCode", table: "TICKET_CHANGE_REQUEST", type: "nvarchar(30)", maxLength: 30, nullable: true);
            migrationBuilder.AddColumn<DateTime>(
                name: "RefundedAt", table: "TICKET_CHANGE_REQUEST", type: "datetime2", nullable: true);

            migrationBuilder.CreateTable(
                name: "WALLET_TRANSACTION",
                columns: table => new
                {
                    WalletTransactionID = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    BalanceAfter = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    BookingID = table.Column<int>(type: "int", nullable: true),
                    Code = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Note = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: true),
                    RequestID = table.Column<int>(type: "int", nullable: true),
                    Type = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    UserID = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WALLET_TRANSACTION", x => x.WalletTransactionID);
                    table.ForeignKey("FK_WALLET_TX_BOOKING", x => x.BookingID, "BOOKING", principalColumn: "BookingID");
                    table.ForeignKey("FK_WALLET_TX_REQUEST", x => x.RequestID, "TICKET_CHANGE_REQUEST", principalColumn: "RequestID");
                    table.ForeignKey("FK_WALLET_TX_USER", x => x.UserID, "USER", principalColumn: "UserID");
                });

            migrationBuilder.CreateTable(
                name: "REVENUE_TRANSACTION",
                columns: table => new
                {
                    RevenueTransactionID = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    BookingID = table.Column<int>(type: "int", nullable: false),
                    Channel = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedByUserID = table.Column<int>(type: "int", nullable: true),
                    Note = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: true),
                    PaymentMethod = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    ShiftID = table.Column<int>(type: "int", nullable: true),
                    Type = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_REVENUE_TRANSACTION", x => x.RevenueTransactionID);
                    table.ForeignKey("FK_REVENUE_BOOKING", x => x.BookingID, "BOOKING", principalColumn: "BookingID");
                    table.ForeignKey("FK_REVENUE_CREATED_BY", x => x.CreatedByUserID, "USER", principalColumn: "UserID");
                    table.ForeignKey("FK_REVENUE_SHIFT", x => x.ShiftID, "SHIFT", principalColumn: "ShiftID");
                });

            migrationBuilder.CreateIndex(name: "IX_WALLET_TRANSACTION_UserID_CreatedAt", table: "WALLET_TRANSACTION", columns: new[] { "UserID", "CreatedAt" });
            migrationBuilder.CreateIndex(name: "IX_WALLET_TRANSACTION_BookingID", table: "WALLET_TRANSACTION", column: "BookingID");
            migrationBuilder.CreateIndex(name: "IX_WALLET_TRANSACTION_RequestID", table: "WALLET_TRANSACTION", column: "RequestID");

            migrationBuilder.CreateIndex(name: "UX_REVENUE_BOOKING_TYPE", table: "REVENUE_TRANSACTION", columns: new[] { "BookingID", "Type" }, unique: true);
            migrationBuilder.CreateIndex(name: "IX_REVENUE_TRANSACTION_CreatedAt", table: "REVENUE_TRANSACTION", column: "CreatedAt");
            migrationBuilder.CreateIndex(name: "IX_REVENUE_TRANSACTION_CreatedByUserID", table: "REVENUE_TRANSACTION", column: "CreatedByUserID");
            migrationBuilder.CreateIndex(name: "IX_REVENUE_TRANSACTION_ShiftID", table: "REVENUE_TRANSACTION", column: "ShiftID");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "REVENUE_TRANSACTION");
            migrationBuilder.DropTable(name: "WALLET_TRANSACTION");

            migrationBuilder.DropColumn(name: "RefundMethod", table: "TICKET_CHANGE_REQUEST");
            migrationBuilder.DropColumn(name: "RefundTransactionCode", table: "TICKET_CHANGE_REQUEST");
            migrationBuilder.DropColumn(name: "RefundedAt", table: "TICKET_CHANGE_REQUEST");

            migrationBuilder.DropColumn(name: "WalletBalance", table: "USER");
        }
    }
}
