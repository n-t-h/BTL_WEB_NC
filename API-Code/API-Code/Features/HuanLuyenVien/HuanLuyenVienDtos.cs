using System.ComponentModel.DataAnnotations;

namespace API_Code.Features.HuanLuyenVien
{
    public class HuanLuyenVienDto
    {
        public int MaPt { get; set; }
        public int MaNguoiDung { get; set; }
        public string TenDangNhap { get; set; } = string.Empty;
        public string HoTen { get; set; } = string.Empty;
        public string SoDienThoai { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public bool TrangThaiHoatDong { get; set; }
        public string ChuyenMon { get; set; } = string.Empty;
        public int SoNamKinhNghiem { get; set; }
        public decimal GiaThueTheoGio { get; set; }
        public string TrangThai { get; set; } = "SAN_SANG";
        public DateTime NgayTao { get; set; }
    }

    public class HuanLuyenVienFilterRequest
    {
        public string? Keyword { get; set; }    // Tìm theo họ tên, username, SĐT hoặc chuyên môn
        public string? TrangThai { get; set; }  // SAN_SANG | DANG_BAN | NGHI_VIEC
        public decimal? GiaMin { get; set; }
        public decimal? GiaMax { get; set; }
        public int Page { get; set; } = 1;
        public int PageSize { get; set; } = 20;
    }

    public class CreateHuanLuyenVienRequest
    {
        [Required(ErrorMessage = "Vui lòng nhập mã người dùng.")]
        [Range(1, int.MaxValue, ErrorMessage = "Mã người dùng phải lớn hơn 0.")]
        public int MaNguoiDung { get; set; }

        [Required(ErrorMessage = "Vui lòng nhập chuyên môn.")]
        [StringLength(150, ErrorMessage = "Chuyên môn tối đa 150 ký tự.")]
        public string ChuyenMon { get; set; } = string.Empty;

        [Range(0, 80, ErrorMessage = "Số năm kinh nghiệm phải từ 0 đến 80.")]
        public int SoNamKinhNghiem { get; set; } = 0;

        [Range(0, 100000000, ErrorMessage = "Giá thuê theo giờ phải từ 0 đến 100.000.000.")]
        public decimal GiaThueTheoGio { get; set; } = 0;

        [Required(ErrorMessage = "Vui lòng chọn trạng thái.")]
        [RegularExpression("^(SAN_SANG|DANG_BAN|NGHI_VIEC)$", ErrorMessage = "Trạng thái chỉ nhận SAN_SANG, DANG_BAN hoặc NGHI_VIEC.")]
        public string TrangThai { get; set; } = "SAN_SANG";
    }

    public class UpdateHuanLuyenVienRequest
    {
        [Required(ErrorMessage = "Vui lòng nhập chuyên môn.")]
        [StringLength(150, ErrorMessage = "Chuyên môn tối đa 150 ký tự.")]
        public string ChuyenMon { get; set; } = string.Empty;

        [Range(0, 80, ErrorMessage = "Số năm kinh nghiệm phải từ 0 đến 80.")]
        public int SoNamKinhNghiem { get; set; } = 0;

        [Range(0, 100000000, ErrorMessage = "Giá thuê theo giờ phải từ 0 đến 100.000.000.")]
        public decimal GiaThueTheoGio { get; set; } = 0;

        [Required(ErrorMessage = "Vui lòng chọn trạng thái.")]
        [RegularExpression("^(SAN_SANG|DANG_BAN|NGHI_VIEC)$", ErrorMessage = "Trạng thái chỉ nhận SAN_SANG, DANG_BAN hoặc NGHI_VIEC.")]
        public string TrangThai { get; set; } = "SAN_SANG";
    }

    public class UpdateTrangThaiPtRequest
    {
        [Required(ErrorMessage = "Vui lòng chọn trạng thái.")]
        [RegularExpression("^(SAN_SANG|DANG_BAN|NGHI_VIEC)$", ErrorMessage = "Trạng thái chỉ nhận SAN_SANG, DANG_BAN hoặc NGHI_VIEC.")]
        public string TrangThai { get; set; } = "SAN_SANG";
    }
}