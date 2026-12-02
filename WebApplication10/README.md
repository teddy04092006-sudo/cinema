# AOV Cinemas – Hệ thống đặt vé xem phim (bản nâng cấp V2)

ASP.NET Core MVC + EF Core (SQL Server). Giao diện tiếng Việt.

## Chạy thử

1. Mở `WebApplication10.csproj` bằng Visual Studio, kiểm tra chuỗi kết nối trong `appsettings.json`.
2. Chạy (F5). Ứng dụng tự `Migrate()` và nạp dữ liệu mẫu, kể cả khi DB cũ đã có dữ liệu
   (migration `UpgradeV2` chỉ **thêm** cột/bảng, không xóa dữ liệu cũ).

| Vai trò | Email | Mật khẩu |
|---|---|---|
| Admin | admin@cinema.vn | Admin@123 |
| Manager | manager@cinema.vn | Manager@123 |
| Staff | staff@cinema.vn | Staff@123 |
| Customer | user@cinema.vn | User@123 |

Hãy đổi các mật khẩu này trước khi đưa lên môi trường thật.

## Những gì đã thay đổi

**Sửa lỗi nền**
- Cấu hình QR không khớp (`VietQr:*` / `Payment:VietQr` / `Payment:Bank`): gom về một mục `Payment:Bank`, xóa class VietQR trùng.
- Giữ ghế đổi từ 10 phút thành **5 phút**; đơn QR có thêm 5 phút để chuyển khoản.
- Đơn chờ thanh toán bỏ dở trước đây chiếm ghế vĩnh viễn: nay có cột `ExpiresAt` và tác vụ nền `PendingOrderCleaner` (30 giây/lần) hủy đơn quá hạn, nhả ghế, trả lại lượt khuyến mãi.
- Doanh thu Dashboard trước đây cộng cả đơn chờ/đã hủy; nay chỉ tính đơn `Completed`.
- Giờ kết thúc suất chiếu tính theo thời lượng phim + 15 phút dọn phòng (trước là cố định 120 phút).
- Chỉ mục duy nhất có điều kiện `UX_SEAT_LOCK_ACTIVE` chống hai người cùng giữ một ghế.

**Tính năng mới**
- Đăng nhập **cookie** + 4 vai trò (Admin, Manager, Staff, Customer); khóa tài khoản hoặc đổi vai trò có hiệu lực ngay ở request kế tiếp.
- Tìm phim theo **ngày phát hành** (từ ngày – đến ngày, thêm tab "Tất cả"); trang **chi tiết phim** (thời lượng, đạo diễn, diễn viên, trailer YouTube nhúng).
- **Giữ ghế bằng AJAX**: bấm ghế là giữ ngay, đồng hồ đếm ngược 5 phút, sơ đồ tự cập nhật mỗi 4 giây.
- `OrderService` + **combo F&B** + thanh toán QR/tiền mặt; giá luôn tính lại ở máy chủ.
- **Email xác nhận vé** kèm QR từng ghế (gửi nền).
- **API soát vé** `POST /api/v1/tickets/verify`.
- **POS bán vé tại quầy** (cần mở ca), **đóng ca** đối soát tiền mặt.
- **Đổi suất / trả vé** cần Manager hoặc Admin duyệt.
- Admin: CRUD phim, suất chiếu, khuyến mãi, F&B, rạp + phòng (tự sinh ghế), người dùng; **báo cáo** doanh thu + xuất CSV.

## Phân quyền

| Khu vực | Customer | Staff | Manager | Admin |
|---|:-:|:-:|:-:|:-:|
| Đặt vé, vé của tôi, gửi yêu cầu đổi/trả | ✓ | ✓ | ✓ | ✓ |
| POS, soát vé, xác nhận thanh toán, tra cứu, mở/đóng ca | | ✓ | ✓ | ✓ |
| Duyệt đổi/trả, xem các ca, báo cáo, phim, suất chiếu, khuyến mãi, F&B | | | ✓ | ✓ |
| Rạp/phòng, người dùng | | | | ✓ |

## Luồng thanh toán QR (khách → nhân viên/quản lý → vé)

1. Khách chọn ghế, thanh toán bằng QR: đơn ở trạng thái **Pending**, thanh toán **Pending** (*Chưa chuyển khoản*), ghế được giữ.
2. Khách chuyển khoản rồi bấm **Tôi đã chuyển khoản**: thanh toán chuyển sang **Submitted** (*Chờ nhân viên xác nhận*). Ghế được giữ thêm tối thiểu 30 phút (`Pricing.ReviewMinutes`). **Chưa có vé, chưa gửi email.** Khách không thể tự xác nhận hay tự hủy ở bước này.
3. Nhân viên hoặc quản lý mở **Đơn chờ thanh toán** (có huy hiệu số đơn mới và tự làm mới), đối chiếu sao kê rồi chọn:
   - **Đã nhận tiền**: đơn thành *Completed*, phát hành vé QR và gửi email. Trang của khách tự chuyển sang vé.
   - **Chưa thấy tiền**: trả về *Chưa chuyển khoản*, khách được báo và có thể chuyển lại.
   - **Hủy**: nhả ghế, trả lại lượt khuyến mãi.
4. Đơn quá hạn mà chưa được xác nhận tự bị hủy bởi `PendingOrderCleaner`.

Không cần migration mới: trạng thái `Submitted` chỉ là một giá trị chuỗi mới trong cột `PaymentStatus` đã có.

## Giao diện và chuyển động

`wwwroot/css/polish.css` và `wwwroot/js/polish.js` thêm: thanh tiến trình cuộn, header thu gọn, hiện dần khi cuộn, thẻ phim nghiêng 3D, hero Ken Burns, hiệu ứng gợn sóng ở nút, đếm số ở thống kê, sơ đồ ghế xuất hiện theo làn sóng, QR có đường quét, màn chờ xác nhận có sóng lan, pháo giấy khi có vé, huy hiệu đơn chờ cho nhân viên. Tất cả tắt khi hệ điều hành bật "giảm chuyển động".

## Cấu hình (`appsettings.json`)

- `Payment:Bank`: tài khoản nhận tiền (BIN, số tài khoản, tên) để tạo VietQR.
- Thanh toán QR **luôn cần nhân viên/quản lý xác nhận** (không còn chế độ `DemoMode`): xem mục *Luồng thanh toán QR* bên dưới.
- `Email`: đặt `Enabled: true` và điền SMTP để gửi thật. Khi `Enabled: false`, email được lưu thành file HTML trong `App_Data/emails/` để xem thử.
- `TicketApi:ApiKey`: khóa cho máy quét ngoài (header `X-Api-Key`). Để trống = tắt.

## API soát vé

```
POST /api/v1/tickets/verify
Content-Type: application/json
X-Api-Key: <khóa>            (hoặc dùng cookie đăng nhập Staff/Manager/Admin)

{ "code": "TK261104AB12CD34" }
```

| HTTP | `code` | Ý nghĩa |
|---|---|---|
| 200 | OK | Hợp lệ, vé được đánh dấu đã dùng |
| 404 | NOT_FOUND | Không có vé |
| 409 | ALREADY_USED / CANCELLED / TOO_EARLY / EXPIRED | Vé đã dùng, đã hủy/hoàn, chưa tới giờ vào (sớm nhất 60 phút trước giờ chiếu), suất đã kết thúc |
| 400 | INVALID_REQUEST | Thiếu mã |
| 401 / 403 | | Chưa xác thực / không đủ quyền |

Việc đổi trạng thái là một câu lệnh `UPDATE ... WHERE TicketStatus = 'Valid'`, nên hai máy quét cùng quét một vé thì chỉ một máy thành công.

## Quy tắc đổi/trả vé

- Chỉ gửi yêu cầu khi đơn đã thanh toán, vé chưa dùng và còn ít nhất 2 giờ trước giờ chiếu.
- Mỗi đơn chỉ có một yêu cầu đang chờ duyệt.
- **Trả vé**: Manager duyệt thì đơn thành *Đã hoàn tiền*, vé bị hủy, ghế được nhả, lượt khuyến mãi được trả lại, và **tiền được hoàn thật** (xem mục *Ví AOV và sổ doanh thu*).
- **Đổi suất**: chỉ sang suất cùng phim; hệ thống tự xếp ghế cùng loại còn trống; giá vé mới không được cao hơn giá đã trả (chênh lệch thấp hơn không hoàn).

## Ví AOV và sổ doanh thu

**Hoàn tiền vào tài khoản khách (Ví AOV).** Mỗi khách có ví nội bộ (`USER.WalletBalance`). Khi Manager duyệt trả vé:
- Đơn **online**: tiền được cộng vào ví của khách, ghi một dòng lịch sử `WALLET_TRANSACTION` (số tiền, số dư sau, mã giao dịch `HT...`, thời điểm) và lưu `RefundMethod/RefundTransactionCode/RefundedAt` trên yêu cầu trả vé. Tất cả nằm trong cùng một transaction với việc đổi trạng thái đơn.
- Đơn **mua tại quầy** (khách vãng lai không có ví): hoàn trực tiếp tại quầy, hệ thống chỉ ghi nhận (`RefundMethod = Counter`).
- Khách xem số dư và lịch sử ở **Ví AOV** (`/Wallet`) trên thanh menu.
- Ở trang thanh toán online có thêm phương thức **Ví AOV**: trừ tiền ngay, đơn hoàn tất và phát hành vé không cần nhân viên xác nhận. Trừ ví bằng một câu `UPDATE ... WHERE WalletBalance >= số tiền` nên ví không bao giờ âm kể cả khi hai đơn thanh toán cùng lúc. Ví chỉ dùng cho đơn online, không dùng ở POS.

**Nhập doanh thu vào đâu: bảng `REVENUE_TRANSACTION` (sổ doanh thu).**
- Một dòng **Sale** (số dương) được ghi đúng lúc đơn chuyển sang *Completed*: nhân viên xác nhận QR, bán tiền mặt ở POS, thanh toán bằng ví. Đơn 0 đồng không ghi.
- Một dòng **Refund** (số âm) được ghi đúng lúc Manager duyệt hoàn tiền.
- Chỉ mục duy nhất `(BookingId, Type)` bảo đảm mỗi đơn chỉ có tối đa một dòng bán và một dòng hoàn.
- Báo cáo (`/admin/reports`) và Dashboard cộng từ sổ này theo **ngày giao dịch**: doanh thu gộp = tổng Sale, hoàn tiền = tổng Refund, doanh thu thuần = gộp − hoàn. Xem từng dòng ở **Sổ doanh thu** (`/admin/reports/ledger`), xuất CSV ở cùng trang.
- Hoàn tiền vào ví không đụng ngăn kéo tiền mặt nên `ExpectedCash` của ca làm việc không đổi. Đơn POS đã hoàn vẫn không còn được tính vào doanh thu ca đang mở như trước.
- Khi khởi động, `DbSeeder.SyncLedger` ghi bổ sung vào sổ các đơn *Completed/Refunded* và các khoản hoàn đã duyệt có từ trước (đánh dấu `Manual`, **không** cộng tiền vào ví của ai).

Luồng thử nhanh: khách `user@cinema.vn` đặt vé bằng QR, nhân viên xác nhận ở *Đơn chờ thanh toán*, khách gửi yêu cầu trả vé (cách giờ chiếu ≥ 2 giờ), Manager duyệt ở *Duyệt đổi/trả* và thấy tiền vào *Ví AOV*, khách đặt vé mới bằng Ví AOV, rồi Manager xem *Báo cáo* và *Sổ doanh thu*.

## Migration

Máy tạo bản nâng cấp này không có `dotnet ef`, nên `20261104090000_UpgradeV2`, `20261113090000_AddWalletAndRevenueLedger` và `CinemaTicketContextModelSnapshot.cs` được viết/sửa **bằng tay** (migration ví và sổ doanh thu chỉ thêm cột/bảng). Để chắc chắn khớp, hãy chạy:

```
dotnet ef migrations has-pending-model-changes
```

Nếu lệnh báo còn thay đổi chưa có trong migration, xóa migration bị lệch rồi tạo lại bằng `dotnet ef migrations add <Tên>` (migration tạo bằng công cụ sẽ thay thế bản viết tay). Trong `Program.cs` có `ConfigureWarnings(... PendingModelChangesWarning ...)` để lệch nhỏ không chặn khởi động; có thể gỡ dòng đó sau khi đã kiểm tra.
