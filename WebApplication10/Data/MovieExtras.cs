namespace WebApplication10.Data;

/// <summary>
/// Thời lượng, đạo diễn, diễn viên của các phim mẫu (tên người là hư cấu, chỉ để minh họa).
/// DbSeeder.SyncV2 dùng bảng này để điền cho các phim đã có sẵn trong CSDL.
/// </summary>
public static class MovieExtras
{
    public static readonly Dictionary<string, (int Minutes, string Director, string Cast)> ByTitle = new()
    {
        ["Cuộc Săn Đuổi Cuối Cùng"] = (118, "Trần Quang Vinh", "Lê Hoàng Nam, Phạm Thu Hà, Đặng Minh Khôi"),
        ["Mùa Hoa Anh Đào Trở Lại"] = (105, "Nguyễn Thùy Linh", "Vũ Anh Tuấn, Hoàng Mai Chi, Bùi Gia Hân"),
        ["Căn Nhà Số 13"] = (98, "Phan Đức Long", "Ngô Thanh Vân Anh, Trịnh Bảo Châu, Đỗ Văn Kiên"),
        ["Hành Tinh Bị Lãng Quên"] = (132, "Lý Minh Quân", "Cao Thái Sơn, Đinh Ngọc Diệp, Mai Hữu Phước"),
        ["Vương Quốc Phép Thuật"] = (92, "Hồ Thu Trang", "Lồng tiếng: Bảo Ngọc, Quốc Huy, Thanh Thủy"),
        ["Tiếng Cười Ngày Tết"] = (102, "Dương Tuấn Kiệt", "Trương Bích Phượng, Lâm Quốc Bảo, Võ Thanh Tùng"),
        ["Bí Mật Phố Cổ"] = (112, "Đoàn Hải Nam", "Tạ Quang Hiếu, Lưu Mỹ Duyên, Kiều Anh Dũng"),
        ["Đường Đua Sinh Tử"] = (124, "Trần Quang Vinh", "Nguyễn Đình Phong, Hà Kiều Oanh, Lương Công Thành"),
        ["Ngọn Hải Đăng Cuối Trời"] = (110, "Nguyễn Thùy Linh", "Phùng Gia Bảo, Tô Khánh Vy, Châu Minh Đạt"),
        ["Mẹ Ơi, Con Về Rồi"] = (96, "Hồ Thu Trang", "Kim Thoa, Lê Xuân Bách, Đặng Hồng Nhung"),
        ["Bóng Ma Trường Cũ"] = (94, "Phan Đức Long", "Vương Thảo My, Ông Tiến Dũng, Lã Bích Ngọc"),
        ["Thám Tử Mèo Mướp"] = (88, "Lý Minh Quân", "Lồng tiếng: Hữu Tín, Mỹ Linh, Văn Toàn"),
        ["Ngày Mai Sẽ Khác"] = (108, "Dương Tuấn Kiệt", "Trần Đức Thịnh, Nguyễn Hạ Vy, Phó Thanh Bình"),
        ["Điệp Vụ Bóng Đêm"] = (121, "Đoàn Hải Nam", "Lê Hoàng Nam, Ninh Dương Thảo, Mạc Văn Khoa"),
        ["Hẹn Em Ở Hội An"] = (103, "Nguyễn Thùy Linh", "Đỗ Nhật Minh, Quách Ngọc Lan, Thái Hòa Phát"),
        ["Cú Đúp Vàng"] = (107, "Dương Tuấn Kiệt", "Hồ Quang Huy, Sầm Tuyết Nhi, Trịnh Văn Lộc"),
        ["Kẻ Săn Ký Ức"] = (127, "Lý Minh Quân", "Cao Thái Sơn, Văn Thùy Dương, Lò Quang Vũ"),
        ["Quán Cà Phê Số 9"] = (99, "Hồ Thu Trang", "Lâm Quốc Bảo, Trương Bích Phượng, Giang Hồng Thái"),
        ["Đảo Rồng Thức Giấc"] = (115, "Trần Quang Vinh", "Lồng tiếng: Bảo Ngọc, Quốc Huy, Duy Khánh"),
        ["Dấu Vết Trên Tuyết"] = (114, "Đoàn Hải Nam", "Tạ Quang Hiếu, Bạch Tuyết Mai, Sơn Thạch Dũng"),
        ["Sắc Màu Tuổi Thơ"] = (95, "Hồ Thu Trang", "Kim Thoa, Bé Gia Hưng, Bé Thảo Nguyên"),
        ["Hồ Sơ Mật 404"] = (119, "Phan Đức Long", "Vũ Anh Tuấn, Lưu Mỹ Duyên, Kiều Anh Dũng"),
        ["Mùa Gió Chướng"] = (111, "Dương Tuấn Kiệt", "Trần Đức Thịnh, Nguyễn Hạ Vy, Lê Thế Hiển"),
        ["Siêu Anh Hùng Tập Sự"] = (101, "Lý Minh Quân", "Châu Minh Đạt, Hoàng Mai Chi, Bùi Văn Lực"),
        ["Trận Chiến Thiên Hà"] = (138, "Trần Quang Vinh", "Cao Thái Sơn, Đinh Ngọc Diệp, Mai Hữu Phước"),
        ["Đêm Trước Giao Thừa"] = (104, "Nguyễn Thùy Linh", "Đỗ Nhật Minh, Quách Ngọc Lan, Phạm Thu Hà")
    };
}
