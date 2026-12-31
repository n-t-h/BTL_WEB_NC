using System.ComponentModel.DataAnnotations;

namespace API_Code.Features.HoaDon
{
    public class HoaDonDto
    {
        public int MaHoaDon { get; set; }
        public string SoHoaDon { get; set; } = string.Empty;
        public int MaHoiVien { get; set; }
        public string MaTheCode { get; set; } = string.Empty;
        public string TenHoiVien { get; set; } = string.Empty;
        public int MaTheTap { get; set; }
        public string TrangThaiTheTap { get; set; } = string.Empty;
        public DateOnly NgayBatDauThe { get; set; }
        public DateOnly NgayHetHanThe { get; set; }
        public decimal TongTienGoc { get; set; }
        public decimal GiamGia { get; set; }
        public decimal ThanhTien { get; set; }
        public decimal SoTienDaTra { get; set; }
        public decimal SoTienConLai { get; set; }
        public string TrangThaiThanhToan { get; set; } = "CHUA_THANH_TOAN";
        public DateTime NgayTao { get; set; }
    }

    public class HoaDonFilterRequest
    {
        public int? MaHoiVien { get; set; }
        public int? MaTheTap { get; set; }
        public string? TrangThaiThanhToan { get; set; } // CHUA_THANH_TOAN | DA_THANH_TOAN | DA_HUY
        public string? Keyword { get; set; }            // Tìm theo số hóa đơn, mã thẻ hoặc tên hội viên
        public DateOnly? TuNgay { get; set; }
        public DateOnly? DenNgay { get; set; }
        public int Page { get; set; } = 1;
        public int PageSize { get; set; } = 20;
    }

    public class CreateHoaDonRequest
    {
        [Range(1, int.MaxValue, ErrorMessage = "Mã hội viên phải lớn hơn 0.")]
        public int MaHoiVien { get; set; }

        [Range(1, int.MaxValue, ErrorMessage = "Mã thẻ tập phải lớn hơn 0.")]
        public int MaTheTap { get; set; }

        // Bỏ trống sẽ tự sinh theo mẫu HD-yyyyMMdd-xxxx (khớp VARCHAR(30) và seed data)
        [StringLength(30, ErrorMessage = "Số hóa đơn tối đa 30 ký tự.")]
        public string? SoHoaDon { get; set; }

        // Bỏ trống sẽ tự lấy don_gia của gói dịch vụ gắn trên thẻ tập
        [Range(0, 9999999999.99, ErrorMessage = "Tổng tiền gốc phải từ 0 đến 9,999,999,999.99.")]
        public decimal? TongTienGoc { get; set; }

        [Range(0, 9999999999.99, ErrorMessage = "Giảm giá phải từ 0 đến 9,999,999,999.99.")]
        public decimal GiamGia { get; set; } = 0;
    }

    public class UpdateHoaDonRequest
    {
        [Required(ErrorMessage = "Vui lòng nhập tổng tiền gốc.")]
        [Range(0, 9999999999.99, ErrorMessage = "Tổng tiền gốc phải từ 0 đến 9,999,999,999.99.")]
        public decimal? TongTienGoc { get; set; }

        [Range(0, 9999999999.99, ErrorMessage = "Giảm giá phải từ 0 đến 9,999,999,999.99.")]
        public decimal GiamGia { get; set; } = 0;
    }
}