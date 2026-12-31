using System.ComponentModel.DataAnnotations;

namespace API_Code.Features.GoiDichVu
{
    // Kết quả phân trang dùng chung (cho Audit Log)
    public class PagedResult<T>
    {
        public List<T> Items { get; set; } = new();
        public int TotalCount { get; set; }
        public int Page { get; set; }
        public int PageSize { get; set; }
        public int TotalPages { get; set; }
    }

    // Dữ liệu trả về của 1 gói dịch vụ
    public class GoiDichVuDto
    {
        public int MaGoi { get; set; }
        public string TenGoi { get; set; } = string.Empty;
        public string LoaiGoi { get; set; } = string.Empty;
        public int ThoiHanNgay { get; set; }
        public int SoBuoiPt { get; set; }
        public decimal DonGia { get; set; }
        public string? MoTa { get; set; }
        public bool DangApDung { get; set; }
    }

    // Dữ liệu gửi lên khi tạo gói mới
    public class CreateGoiDichVuRequest
    {
        [Required(ErrorMessage = "Tên gói dịch vụ không được để trống")]
        [StringLength(100, MinimumLength = 2, ErrorMessage = "Tên gói từ 2 đến 100 ký tự")]
        public string TenGoi { get; set; } = string.Empty;

        [Required(ErrorMessage = "Loại gói không được để trống")]
        [RegularExpression("^(THEO_THANG|THEO_NAM|COMBO_PT)$",
            ErrorMessage = "Loại gói phải là THEO_THANG, THEO_NAM hoặc COMBO_PT")]
        public string LoaiGoi { get; set; } = string.Empty;

        [Range(1, 3650, ErrorMessage = "Thời hạn gói từ 1 đến 3650 ngày")]
        public int ThoiHanNgay { get; set; }

        [Range(0, 500, ErrorMessage = "Số buổi PT không được âm")]
        public int SoBuoiPt { get; set; } = 0;

        [Range(0, 1000000000, ErrorMessage = "Đơn giá phải lớn hơn hoặc bằng 0")]
        public decimal DonGia { get; set; }

        public string? MoTa { get; set; }

        [StringLength(255)]
        public string? LyDo { get; set; }
    }

    // Dữ liệu gửi lên khi chỉnh sửa gói
    public class UpdateGoiDichVuRequest
    {
        [Required(ErrorMessage = "Tên gói dịch vụ không được để trống")]
        [StringLength(100, MinimumLength = 2, ErrorMessage = "Tên gói từ 2 đến 100 ký tự")]
        public string TenGoi { get; set; } = string.Empty;

        [Required(ErrorMessage = "Loại gói không được để trống")]
        [RegularExpression("^(THEO_THANG|THEO_NAM|COMBO_PT)$",
            ErrorMessage = "Loại gói phải là THEO_THANG, THEO_NAM hoặc COMBO_PT")]
        public string LoaiGoi { get; set; } = string.Empty;

        [Range(1, 3650, ErrorMessage = "Thời hạn gói từ 1 đến 3650 ngày")]
        public int ThoiHanNgay { get; set; }

        [Range(0, 500, ErrorMessage = "Số buổi PT không được âm")]
        public int SoBuoiPt { get; set; } = 0;

        [Range(0, 1000000000, ErrorMessage = "Đơn giá phải lớn hơn hoặc bằng 0")]
        public decimal DonGia { get; set; }

        public string? MoTa { get; set; }

        [Required(ErrorMessage = "Vui lòng nhập lý do chỉnh sửa để ghi nhận Audit Log")]
        [StringLength(255, MinimumLength = 2, ErrorMessage = "Lý do từ 2 đến 255 ký tự")]
        public string LyDo { get; set; } = string.Empty;
    }

    // Dữ liệu gửi lên khi ngừng áp dụng / kích hoạt lại gói
    public class ThayDoiTrangThaiGoiRequest
    {
        public bool DangApDung { get; set; }

        [Required(ErrorMessage = "Vui lòng nhập lý do thay đổi trạng thái gói")]
        [StringLength(255, MinimumLength = 2, ErrorMessage = "Lý do từ 2 đến 255 ký tự")]
        public string LyDo { get; set; } = string.Empty;
    }

    // Bộ lọc khi xem Audit Log
    public class AuditLogFilterRequest
    {
        public int? MaTheTap { get; set; }
        public int? MaGoi { get; set; }
        public string? LoaiThaoTac { get; set; }
        public DateTime? TuNgay { get; set; }
        public DateTime? DenNgay { get; set; }
        public int Page { get; set; } = 1;
        public int PageSize { get; set; } = 20;
    }

    // Dữ liệu trả về của 1 dòng Audit Log
    public class AuditLogResponseDto
    {
        public int MaLichSu { get; set; }
        public int? MaTheTap { get; set; }
        public string? MaTheCode { get; set; }
        public int? MaGoi { get; set; }
        public string? TenGoi { get; set; }
        public int MaNguoiThucHien { get; set; }
        public string TenNguoiThucHien { get; set; } = string.Empty;
        public string LoaiThaoTac { get; set; } = string.Empty;
        public string? GiaTriCu { get; set; }
        public string? GiaTriMoi { get; set; }
        public string? LyDo { get; set; }
        public DateTime ThoiGianThayDoi { get; set; }
    }
}