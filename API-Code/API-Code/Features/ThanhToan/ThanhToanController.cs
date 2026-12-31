using API_Code.Features.GoiDichVu;
using Microsoft.AspNetCore.Mvc;

namespace API_Code.Features.ThanhToan
{
    [ApiController]
    [Route("api/thanh-toan")]
    public class ThanhToanController : ControllerBase
    {
        private readonly ThanhToanService _service;

        public ThanhToanController(ThanhToanService service)
        {
            _service = service;
        }

        // GET: api/thanh-toan?maHoaDon=1&maHoiVien=1&hinhThucThanhToan=CHUYEN_KHOAN&keyword=VCB&tuNgay=2026-12-01&denNgay=2026-12-31&page=1&pageSize=20
        [HttpGet]
        public async Task<ActionResult<PagedResult<ThanhToanDto>>> GetAll(
            [FromQuery] ThanhToanFilterRequest filter)
        {
            try
            {
                var result = await _service.GetAllAsync(filter);
                return Ok(result);
            }
            catch (BusinessException ex)
            {
                return StatusCode(ex.StatusCode, new { message = ex.Message });
            }
        }

        // GET: api/thanh-toan/1
        [HttpGet("{maGiaoDich:int}")]
        public async Task<ActionResult<ThanhToanDto>> GetById(int maGiaoDich)
        {
            try
            {
                var result = await _service.GetByIdAsync(maGiaoDich);
                return Ok(result);
            }
            catch (BusinessException ex)
            {
                return StatusCode(ex.StatusCode, new { message = ex.Message });
            }
        }

        // GET: api/thanh-toan/hoa-don/1
        // Lấy toàn bộ lịch sử giao dịch thanh toán của một hóa đơn
        [HttpGet("hoa-don/{maHoaDon:int}")]
        public async Task<ActionResult<List<ThanhToanDto>>> GetByHoaDon(int maHoaDon)
        {
            try
            {
                var result = await _service.GetByHoaDonAsync(maHoaDon);
                return Ok(result);
            }
            catch (BusinessException ex)
            {
                return StatusCode(ex.StatusCode, new { message = ex.Message });
            }
        }

        // GET: api/thanh-toan/doanh-thu-theo-thang?tuThang=2026-01&denThang=2026-12
        // Đọc báo cáo doanh thu từ view v_doanh_thu_theo_thang
        [HttpGet("doanh-thu-theo-thang")]
        public async Task<ActionResult<List<DoanhThuThangDto>>> GetDoanhThuTheoThang(
            [FromQuery] string? tuThang,
            [FromQuery] string? denThang)
        {
            try
            {
                var result = await _service.GetDoanhThuTheoThangAsync(tuThang, denThang);
                return Ok(result);
            }
            catch (BusinessException ex)
            {
                return StatusCode(ex.StatusCode, new { message = ex.Message });
            }
        }

        // POST: api/thanh-toan
        // Ghi nhận giao dịch thanh toán (trả 1 phần hoặc trả đủ)
        // Khi tổng tiền đã trả >= thanh_tien: hóa đơn -> DA_THANH_TOAN và thẻ CHO_KICH_HOAT -> DANG_HOAT_DONG
        [HttpPost]
        public async Task<ActionResult<ThanhToanResultDto>> Create(
            [FromBody] CreateThanhToanRequest req)
        {
            try
            {
                var result = await _service.CreateAsync(req);
                return CreatedAtAction(
                    nameof(GetById),
                    new { maGiaoDich = result.GiaoDich.MaGiaoDich },
                    result);
            }
            catch (BusinessException ex)
            {
                return StatusCode(ex.StatusCode, new { message = ex.Message });
            }
        }
    }
}