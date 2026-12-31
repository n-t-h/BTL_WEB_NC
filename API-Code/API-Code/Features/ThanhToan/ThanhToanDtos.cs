using System.ComponentModel.DataAnnotations;

namespace API_Code.Features.ThanhToan
{
    public class ThanhToanDto
    {
        public int MaGiaoDich { get; set; }
        public int MaHoaDon { get; set; }
        public string SoHoaDon { get; set; } = string.Empty;
        public int MaHoiVien { get; set; }
        public string MaTheCode { get; set; } = string.Empty;
        public string TenHoiVien { get; set; } = string.Empty;
        public int MaTheTap { get; set; }
        public string TrangThaiTheTap { get; set; } = string.Empty;
        public decimal ThanhTienHoaDon { get; set; }
        public string TrangThaiHoaDon { get; set; } = string.Empty;
        public decimal SoTienDaTra { get; set; }
        public string HinhThucThanhToan { get; set; } = string.Empty;
        public string? MaThamChieuNganHang { get; set; }
        public DateTime ThoiGianThanhToan { get; set; }
    }

    public class ThanhToanResultDto
    {
        public ThanhToanDto GiaoDich { get; set; } = new();
        public decimal TongDaTraHoaDon { get; set; }
        public decimal SoTienConLai { get; set; }
        public string TrangThaiHoaDon { get; set; } = string.Empty;
        public string TrangThaiTheTap { get; set; } = string.Empty;
        public bool DaKichHoatTheTap { get; set; }
        public string ThongBao { get; set; } = string.Empty;
    }

    public class ThanhToanFilterRequest
    {
        public int? MaHoaDon { get; set; }
        public int? MaHoiVien { get; set; }
        public string? HinhThucThanhToan { get; set; } // TIEN_MAT | CHUYEN_KHOAN | VNPAY | MOMO
        public string? Keyword { get; set; }           // Tìm theo số hóa đơn, mã tham chiếu, mã thẻ hoặc tên hội viên
        public DateOnly? TuNgay { get; set; }
        public DateOnly? DenNgay { get; set; }
        public int Page { get; set; } = 1;
        public int PageSize { get; set; } = 20;
    }

    public class CreateThanhToanRequest
    {
        [Range(1, int.MaxValue, ErrorMessage = "Mã hóa đơn phải lớn hơn 0.")]
        public int MaHoaDon { get; set; }

        [Required(ErrorMessage = "Vui lòng nhập số tiền thanh toán.")]
        [Range(0.01, 9999999999.99, ErrorMessage = "Số tiền thanh toán phải lớn hơn 0 và tối đa 9,999,999,999.99.")]
        public decimal? SoTienDaTra { get; set; }

        [Required(ErrorMessage = "Vui lòng chọn hình thức thanh toán.")]
        [StringLength(20, ErrorMessage = "Hình thức thanh toán tối đa 20 ký tự.")]
        public string HinhThucThanhToan { get; set; } = string.Empty;

        // Bỏ trống hệ thống sẽ tự sinh mã tham chiếu duy nhất (tránh lỗi UNIQUE với nhiều dòng NULL trong SQL Server)
        [StringLength(100, ErrorMessage = "Mã tham chiếu tối đa 100 ký tự.")]
        public string? MaThamChieuNganHang { get; set; }

        // Bỏ trống mặc định lấy thời gian hiện tại (GETDATE())
        public DateTime? ThoiGianThanhToan { get; set; }
    }

    public class DoanhThuThangDto
    {
        public string Thang { get; set; } = string.Empty;
        public int TongSoGiaoDich { get; set; }
        public decimal TongDoanhThu { get; set; }
    }
}