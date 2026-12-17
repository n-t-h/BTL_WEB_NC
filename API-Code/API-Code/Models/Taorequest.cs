namespace API_Code.Models
{
    public class Taorequest
    {
        public string User { get; set; } = string.Empty; // Tên đăng nhập
        public string Password { get; set; } = string.Empty; // Mật khẩu
        public string HoTen { get; set; } = string.Empty; // Họ và tên đầy đủ
        public string SoDienThoai { get; set; } = string.Empty; // Số điện thoại (UNIQUE trong SQL)
        public string Email { get; set; } = string.Empty; // Email (UNIQUE trong SQL)
        public string VaiTro { get; set; } = "HOI_VIEN"; // Mặc định HOI_VIEN (ADMIN / PT / HOI_VIEN)
    }
}
