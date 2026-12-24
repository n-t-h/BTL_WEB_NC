using System.ComponentModel.DataAnnotations;

namespace API_GoiDichVu_AuditLog.Models
{
    public class CreateUpdateGoiDichVuRequest
    {
        [Required(ErrorMessage = "Tên gói không được để trống")]
        public string TenGoi { get; set; } = string.Empty;

        [Required(ErrorMessage = "Loại gói không được để trống")]
        public string LoaiGoi { get; set; } = string.Empty;

        public int? ThoiHanNgay { get; set; }
        public int? SoBuoiPt { get; set; }

        [Range(0, double.MaxValue, ErrorMessage = "Giá tiền phải >= 0")]
        public decimal GiaTien { get; set; }

        public string? MoTa { get; set; }
        public bool DangApDung { get; set; } = true;
    }

    public class UpdateTrangThaiGoiRequest
    {
        public bool DangApDung { get; set; }
        public string? LyDo { get; set; }
    }

    public class GoiDichVuResponse
    {
        public int MaGoi { get; set; }
        public string TenGoi { get; set; } = string.Empty;
        public string LoaiGoi { get; set; } = string.Empty;
        public int? ThoiHanNgay { get; set; }
        public int? SoBuoiPt { get; set; }
        public decimal GiaTien { get; set; }
        public string? MoTa { get; set; }
        public bool DangApDung { get; set; }
    }

    public class AuditLogGoiResponse
    {
        public int MaLichSu { get; set; }
        public int MaTheTap { get; set; }
        public int MaNguoiThucHien { get; set; }
        public string LoaiThaoTac { get; set; } = string.Empty;
        public string? GiaTriCu { get; set; }
        public string? GiaTriMoi { get; set; }
        public string? LyDo { get; set; }
        public DateTime ThoiGianThayDoi { get; set; }
    }
}