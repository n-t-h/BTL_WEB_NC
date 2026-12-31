using System.ComponentModel.DataAnnotations;

namespace API_Code.Features.BuoiTap
{
    public class BuoiTapDto
    {
        public int MaBuoiTap { get; set; }
        public int MaLichTap { get; set; }
        public int MaHoiVien { get; set; }
        public string MaTheCode { get; set; } = string.Empty;
        public string TenHoiVien { get; set; } = string.Empty;
        public int MaPt { get; set; }
        public string TenPt { get; set; } = string.Empty;
        public int MaCoSo { get; set; }
        public string TenPhongThietBi { get; set; } = string.Empty;
        public DateTime ThoiGianBatDau { get; set; }
        public DateTime ThoiGianKetThuc { get; set; }
        public string TrangThaiLichTap { get; set; } = string.Empty;
        public DateTime ThoiGianDiemDanh { get; set; }
        public string? NoiDungBaiTap { get; set; }
        public string? GhiChuCuaPt { get; set; }
        public int? DanhGiaSao { get; set; }
    }

    public class BuoiTapFilterRequest
    {
        public int? MaLichTap { get; set; }
        public int? MaHoiVien { get; set; }
        public int? MaPt { get; set; }
        public int? DanhGiaMin { get; set; } // 1..5
        public int? DanhGiaMax { get; set; } // 1..5
        public string? Keyword { get; set; } // Tìm theo mã thẻ, tên hội viên, tên PT hoặc nội dung bài tập
        public DateOnly? TuNgay { get; set; }
        public DateOnly? DenNgay { get; set; }
        public int Page { get; set; } = 1;
        public int PageSize { get; set; } = 20;
    }

    public class CreateBuoiTapRequest
    {
        [Range(1, int.MaxValue, ErrorMessage = "Mã lịch tập phải lớn hơn 0.")]
        public int MaLichTap { get; set; }

        // Bỏ trống sẽ tự lấy thời gian hiện tại của server
        public DateTime? ThoiGianDiemDanh { get; set; }

        [StringLength(255, ErrorMessage = "Nội dung bài tập tối đa 255 ký tự.")]
        public string? NoiDungBaiTap { get; set; }

        [StringLength(4000, ErrorMessage = "Ghi chú của PT tối đa 4000 ký tự.")]
        public string? GhiChuCuaPt { get; set; }

        [Range(1, 5, ErrorMessage = "Đánh giá sao phải từ 1 đến 5.")]
        public int? DanhGiaSao { get; set; }
    }

    public class UpdateBuoiTapRequest
    {
        // Bỏ trống nếu muốn giữ nguyên thời gian điểm danh cũ
        public DateTime? ThoiGianDiemDanh { get; set; }

        [StringLength(255, ErrorMessage = "Nội dung bài tập tối đa 255 ký tự.")]
        public string? NoiDungBaiTap { get; set; }

        [StringLength(4000, ErrorMessage = "Ghi chú của PT tối đa 4000 ký tự.")]
        public string? GhiChuCuaPt { get; set; }

        [Range(1, 5, ErrorMessage = "Đánh giá sao phải từ 1 đến 5.")]
        public int? DanhGiaSao { get; set; }
    }

    public class DanhGiaBuoiTapRequest
    {
        [Required(ErrorMessage = "Vui lòng chọn số sao đánh giá (từ 1 đến 5).")]
        [Range(1, 5, ErrorMessage = "Đánh giá sao phải từ 1 đến 5.")]
        public int? DanhGiaSao { get; set; }
    }
}