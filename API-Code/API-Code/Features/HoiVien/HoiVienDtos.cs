using System.ComponentModel.DataAnnotations;

namespace API_Code.Features.HoiVien
{
    public class HoiVienDto
    {
        public int MaHoiVien { get; set; }
        public int MaNguoiDung { get; set; }
        public string TenDangNhap { get; set; } = string.Empty;
        public string HoTen { get; set; } = string.Empty;
        public string SoDienThoai { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public bool TrangThaiHoatDong { get; set; }
        public string MaTheCode { get; set; } = string.Empty;
        public string MaQrToken { get; set; } = string.Empty;
        public DateOnly? NgaySinh { get; set; }
        public string GioiTinh { get; set; } = "KHAC";
        public string? LienHeKhanCap { get; set; }
        public DateTime NgayTao { get; set; }
    }

    public class HoiVienFilterRequest
    {
        public string? Keyword { get; set; }
        public bool? TrangThaiHoatDong { get; set; }
        public int Page { get; set; } = 1;
        public int PageSize { get; set; } = 20;
    }

    public class CreateHoiVienRequest
    {
        [Required(ErrorMessage = "Vui lòng nhập mã người dùng.")]
        [Range(1, int.MaxValue, ErrorMessage = "Mã người dùng phải lớn hơn 0.")]
        public int MaNguoiDung { get; set; }

        [StringLength(20, ErrorMessage = "Mã thẻ tối đa 20 ký tự.")]
        public string? MaTheCode { get; set; } // Bỏ trống sẽ tự sinh theo dạng HV-2026-xxx

        public DateOnly? NgaySinh { get; set; }

        [Required(ErrorMessage = "Vui lòng chọn giới tính.")]
        [RegularExpression("^(NAM|NU|KHAC)$", ErrorMessage = "Giới tính chỉ nhận NAM, NU hoặc KHAC.")]
        public string GioiTinh { get; set; } = "KHAC";

        [StringLength(100, ErrorMessage = "Liên hệ khẩn cấp tối đa 100 ký tự.")]
        public string? LienHeKhanCap { get; set; }
    }

    public class UpdateHoiVienRequest
    {
        public DateOnly? NgaySinh { get; set; }

        [Required(ErrorMessage = "Vui lòng chọn giới tính.")]
        [RegularExpression("^(NAM|NU|KHAC)$", ErrorMessage = "Giới tính chỉ nhận NAM, NU hoặc KHAC.")]
        public string GioiTinh { get; set; } = "KHAC";

        [StringLength(100, ErrorMessage = "Liên hệ khẩn cấp tối đa 100 ký tự.")]
        public string? LienHeKhanCap { get; set; }
    }
}