using System.ComponentModel.DataAnnotations;

namespace API_Code.Features.LichTapPt
{
    public class LichTapPtDto
    {
        public int MaLichTap { get; set; }
        public int MaHoiVien { get; set; }
        public string MaTheCode { get; set; } = string.Empty;
        public string TenHoiVien { get; set; } = string.Empty;
        public int MaPt { get; set; }
        public string TenPt { get; set; } = string.Empty;
        public int MaCoSo { get; set; }
        public string TenPhongThietBi { get; set; } = string.Empty;
        public string PhanLoaiCoSo { get; set; } = string.Empty;
        public DateTime ThoiGianBatDau { get; set; }
        public DateTime ThoiGianKetThuc { get; set; }
        public string TrangThai { get; set; } = "CHO_DUYET";
        public string? LyDoHuy { get; set; }
        public DateTime NgayTao { get; set; }
    }

    public class LichTapPtFilterRequest
    {
        public int? MaHoiVien { get; set; }
        public int? MaPt { get; set; }
        public int? MaCoSo { get; set; }
        public string? TrangThai { get; set; } // CHO_DUYET | DA_XAC_NHAN | HOAN_THANH | DA_HUY
        public string? Keyword { get; set; }   // Tìm theo mã thẻ, tên hội viên, tên PT hoặc tên cơ sở
        public DateOnly? TuNgay { get; set; }
        public DateOnly? DenNgay { get; set; }
        public int Page { get; set; } = 1;
        public int PageSize { get; set; } = 20;
    }

    public class CreateLichTapPtRequest
    {
        [Range(1, int.MaxValue, ErrorMessage = "Mã hội viên phải lớn hơn 0.")]
        public int MaHoiVien { get; set; }

        [Range(1, int.MaxValue, ErrorMessage = "Mã huấn luyện viên (PT) phải lớn hơn 0.")]
        public int MaPt { get; set; }

        [Range(1, int.MaxValue, ErrorMessage = "Mã phòng tập/thiết bị phải lớn hơn 0.")]
        public int MaCoSo { get; set; }

        [Required(ErrorMessage = "Vui lòng chọn thời gian bắt đầu.")]
        public DateTime? ThoiGianBatDau { get; set; }

        [Required(ErrorMessage = "Vui lòng chọn thời gian kết thúc.")]
        public DateTime? ThoiGianKetThuc { get; set; }
    }

    public class UpdateLichTapPtRequest
    {
        [Range(1, int.MaxValue, ErrorMessage = "Mã huấn luyện viên (PT) phải lớn hơn 0.")]
        public int MaPt { get; set; }

        [Range(1, int.MaxValue, ErrorMessage = "Mã phòng tập/thiết bị phải lớn hơn 0.")]
        public int MaCoSo { get; set; }

        [Required(ErrorMessage = "Vui lòng chọn thời gian bắt đầu.")]
        public DateTime? ThoiGianBatDau { get; set; }

        [Required(ErrorMessage = "Vui lòng chọn thời gian kết thúc.")]
        public DateTime? ThoiGianKetThuc { get; set; }
    }

    public class HoanThanhLichTapPtRequest
    {
        [Range(1, int.MaxValue, ErrorMessage = "Mã thẻ tập phải lớn hơn 0.")]
        public int? MaTheTap { get; set; } // Để trống sẽ tự chọn thẻ DANG_HOAT_DONG còn buổi PT gần hết hạn nhất
    }

    public class HuyLichTapPtRequest
    {
        [StringLength(255, ErrorMessage = "Lý do hủy tối đa 255 ký tự.")]
        public string? LyDoHuy { get; set; }
    }
}