using System.ComponentModel.DataAnnotations;

namespace API_Code.Features.PhongTapThietBi
{
    public class PhongTapThietBiDto
    {
        public int MaCoSo { get; set; }
        public string TenPhongThietBi { get; set; } = string.Empty;
        public string PhanLoai { get; set; } = "PHONG_TAP";
        public int SucChuaToiDa { get; set; } = 1;
        public string TrangThai { get; set; } = "HOAT_DONG";
    }

    public class PhongTapThietBiFilterRequest
    {
        public string? Keyword { get; set; }   // Tìm theo tên phòng / thiết bị
        public string? PhanLoai { get; set; }  // PHONG_TAP | THIET_BI
        public string? TrangThai { get; set; } // HOAT_DONG | BAO_TRI | HONG
        public int Page { get; set; } = 1;
        public int PageSize { get; set; } = 20;
    }

    public class CreatePhongTapThietBiRequest
    {
        [Required(ErrorMessage = "Vui lòng nhập tên phòng tập hoặc thiết bị.")]
        [StringLength(100, ErrorMessage = "Tên phòng tập/thiết bị tối đa 100 ký tự.")]
        public string TenPhongThietBi { get; set; } = string.Empty;

        [Required(ErrorMessage = "Vui lòng chọn phân loại.")]
        [RegularExpression("^(PHONG_TAP|THIET_BI)$", ErrorMessage = "Phân loại chỉ nhận PHONG_TAP hoặc THIET_BI.")]
        public string PhanLoai { get; set; } = "PHONG_TAP";

        [Range(1, 10000, ErrorMessage = "Sức chứa tối đa phải từ 1 đến 10000.")]
        public int SucChuaToiDa { get; set; } = 1;

        [Required(ErrorMessage = "Vui lòng chọn trạng thái.")]
        [RegularExpression("^(HOAT_DONG|BAO_TRI|HONG)$", ErrorMessage = "Trạng thái chỉ nhận HOAT_DONG, BAO_TRI hoặc HONG.")]
        public string TrangThai { get; set; } = "HOAT_DONG";
    }

    public class UpdatePhongTapThietBiRequest
    {
        [Required(ErrorMessage = "Vui lòng nhập tên phòng tập hoặc thiết bị.")]
        [StringLength(100, ErrorMessage = "Tên phòng tập/thiết bị tối đa 100 ký tự.")]
        public string TenPhongThietBi { get; set; } = string.Empty;

        [Required(ErrorMessage = "Vui lòng chọn phân loại.")]
        [RegularExpression("^(PHONG_TAP|THIET_BI)$", ErrorMessage = "Phân loại chỉ nhận PHONG_TAP hoặc THIET_BI.")]
        public string PhanLoai { get; set; } = "PHONG_TAP";

        [Range(1, 10000, ErrorMessage = "Sức chứa tối đa phải từ 1 đến 10000.")]
        public int SucChuaToiDa { get; set; } = 1;

        [Required(ErrorMessage = "Vui lòng chọn trạng thái.")]
        [RegularExpression("^(HOAT_DONG|BAO_TRI|HONG)$", ErrorMessage = "Trạng thái chỉ nhận HOAT_DONG, BAO_TRI hoặc HONG.")]
        public string TrangThai { get; set; } = "HOAT_DONG";
    }

    public class UpdateTrangThaiCoSoRequest
    {
        [Required(ErrorMessage = "Vui lòng chọn trạng thái.")]
        [RegularExpression("^(HOAT_DONG|BAO_TRI|HONG)$", ErrorMessage = "Trạng thái chỉ nhận HOAT_DONG, BAO_TRI hoặc HONG.")]
        public string TrangThai { get; set; } = "HOAT_DONG";
    }
}