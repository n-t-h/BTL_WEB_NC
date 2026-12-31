using System.ComponentModel.DataAnnotations;

namespace API_Code.Features.CheckIn
{
    public class CheckInDto
    {
        public int MaCheckin { get; set; }
        public int MaHoiVien { get; set; }
        public string MaTheCode { get; set; } = string.Empty;
        public string TenHoiVien { get; set; } = string.Empty;
        public DateTime GioVao { get; set; }
        public DateTime? GioRa { get; set; }
        public string PhuongThucQuet { get; set; } = "MA_QR";
        public bool HopLe { get; set; }
        public string? GhiChu { get; set; }
    }

    public class CheckInFilterRequest
    {
        public int? MaHoiVien { get; set; }
        public string? Keyword { get; set; }        // Tìm theo mã thẻ (HV-...) hoặc tên hội viên
        public string? PhuongThucQuet { get; set; } // MA_QR | THU_CONG
        public bool? HopLe { get; set; }
        public bool? DangTrongPhong { get; set; }   // true: hop_le = 1 và gio_ra IS NULL
        public DateOnly? TuNgay { get; set; }
        public DateOnly? DenNgay { get; set; }
        public int Page { get; set; } = 1;
        public int PageSize { get; set; } = 20;
    }

    public class CheckInQrRequest
    {
        [Required(ErrorMessage = "Vui lòng truyền mã QR token.")]
        [StringLength(255, ErrorMessage = "Mã QR token tối đa 255 ký tự.")]
        public string MaQrToken { get; set; } = string.Empty;

        [StringLength(255, ErrorMessage = "Ghi chú tối đa 255 ký tự.")]
        public string? GhiChu { get; set; }
    }

    public class CheckInThuCongRequest
    {
        [Range(1, int.MaxValue, ErrorMessage = "Mã hội viên phải lớn hơn 0.")]
        public int? MaHoiVien { get; set; }

        [StringLength(20, ErrorMessage = "Mã thẻ tối đa 20 ký tự.")]
        public string? MaTheCode { get; set; }

        [StringLength(255, ErrorMessage = "Ghi chú tối đa 255 ký tự.")]
        public string? GhiChu { get; set; }
    }

    public class CheckOutRequest
    {
        [StringLength(255, ErrorMessage = "Ghi chú tối đa 255 ký tự.")]
        public string? GhiChu { get; set; }
    }
}