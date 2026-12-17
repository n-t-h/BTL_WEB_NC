namespace API_Code.Models
{
    public class LoginRequest
    {
        public string User { get; set; } = string.Empty; // Tạo biến lưu dữ liệu
        public string Password { get; set; } = string.Empty;
    }
}
