using System.ComponentModel.DataAnnotations;

namespace API_Code.Features.TheTap
{
    public class TheTapDto
    {
        public int MaTheTap { get; set; }
        public int MaHoiVien { get; set; }
        public string MaTheCode { get; set; } = string.Empty;
        public string TenHoiVien { get; set; } = string.Empty;
        public int MaGoi { get; set; }
        public string TenGoi { get; set; } = string.Empty;
        public string LoaiGoi { get; set; } = string.Empty;
        public decimal DonGia { get; set; }
        public DateOnly? NgayBatDau { get; set; }
        public DateOnly? NgayHetHan { get; set; }
        public int SoBuoiConLai { get; set; }
        public string TrangThai { get; set; } = string.Empty;
    }

    public class TheTapFilterRequest
    {
        public int? MaHoiVien { get; set; }
        public int? MaGoi { get; set; }
        public string? TrangThai { get; set; } // CHO_KICH_HOAT | DANG_HOAT_DONG | HET_HAN | BAO_LUU
        public string? Keyword { get; set; }   // Tìm theo mã thẻ (HV-...) hoặc tên hội viên / tên gói
        public int Page { get; set; } = 1;
        public int PageSize { get; set; } = 20;
    }

    public class CreateTheTapRequest
    {
        [Required(ErrorMessage = "Vui lòng nhập mã hội viên.")]
        [Range(1, int.MaxValue, ErrorMessage = "Mã hội viên phải lớn hơn 0.")]
        public int MaHoiVien { get; set; }

        [Required(ErrorMessage = "Vui lòng nhập mã gói dịch vụ.")]
        [Range(1, int.MaxValue, ErrorMessage = "Mã gói dịch vụ phải lớn hơn 0.")]
        public int MaGoi { get; set; }

        public DateOnly? NgayBatDau { get; set; } // Bỏ trống sẽ lấy ngày hôm nay

        public bool KichHoatNgay { get; set; } = true; // false -> CHO_KICH_HOAT

        [StringLength(500, ErrorMessage = "Lý do tối đa 500 ký tự.")]
        public string? LyDo { get; set; }
    }

    public class KichHoatTheTapRequest
    {
        public DateOnly? NgayBatDau { get; set; } // Bỏ trống sẽ lấy ngày hôm nay

        [StringLength(500, ErrorMessage = "Lý do tối đa 500 ký tự.")]
        public string? LyDo { get; set; }
    }

    public class GiaHanTheTapRequest
    {
        // Bỏ trống sẽ tự cộng đúng thoi_han_ngay của gói hiện tại
        [Range(1, 3650, ErrorMessage = "Số ngày gia hạn phải từ 1 đến 3650.")]
        public int? SoNgayThem { get; set; }

        // Bỏ trống sẽ tự cộng đúng so_buoi_pt của gói hiện tại
        [Range(0, 1000, ErrorMessage = "Số buổi PT cộng thêm phải từ 0 đến 1000.")]
        public int? SoBuoiPtThem { get; set; }

        [Required(ErrorMessage = "Vui lòng nhập lý do gia hạn.")]
        [StringLength(500, ErrorMessage = "Lý do tối đa 500 ký tự.")]
        public string LyDo { get; set; } = string.Empty;
    }

    public class BaoLuuTheTapRequest
    {
        public bool TamDung { get; set; } = true; // true -> BAO_LUU, false -> mở lại DANG_HOAT_DONG

        [Required(ErrorMessage = "Vui lòng nhập lý do bảo lưu / mở bảo lưu.")]
        [StringLength(500, ErrorMessage = "Lý do tối đa 500 ký tự.")]
        public string LyDo { get; set; } = string.Empty;
    }

    public class NangCapTheTapRequest
    {
        [Required(ErrorMessage = "Vui lòng nhập mã gói mới.")]
        [Range(1, int.MaxValue, ErrorMessage = "Mã gói mới phải lớn hơn 0.")]
        public int MaGoiMoi { get; set; }

        public bool CongDonThoiHan { get; set; } = true;  // true: cộng vào ngày hết hạn cũ (nếu còn hạn)
        public bool CongDonBuoiPt { get; set; } = true;   // true: cộng dồn số buổi PT còn lại

        [Required(ErrorMessage = "Vui lòng nhập lý do nâng cấp gói.")]
        [StringLength(500, ErrorMessage = "Lý do tối đa 500 ký tự.")]
        public string LyDo { get; set; } = string.Empty;
    }
}