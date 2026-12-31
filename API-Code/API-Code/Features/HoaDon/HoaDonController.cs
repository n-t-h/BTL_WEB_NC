using API_Code.Features.GoiDichVu;
using Microsoft.AspNetCore.Mvc;

namespace API_Code.Features.HoaDon
{
    [ApiController]
    [Route("api/hoa-don")]
    public class HoaDonController : ControllerBase
    {
        private readonly HoaDonService _service;

        public HoaDonController(HoaDonService service)
        {
            _service = service;
        }

        // GET: api/hoa-don?maHoiVien=1&maTheTap=1&trangThaiThanhToan=CHUA_THANH_TOAN&keyword=HD-2026&tuNgay=2026-12-01&denNgay=2026-12-31&page=1&pageSize=20
        [HttpGet]
        public async Task<ActionResult<PagedResult<HoaDonDto>>> GetAll(
            [FromQuery] HoaDonFilterRequest filter)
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

        // GET: api/hoa-don/1
        [HttpGet("{maHoaDon:int}")]
        public async Task<ActionResult<HoaDonDto>> GetById(int maHoaDon)
        {
            try
            {
                var result = await _service.GetByIdAsync(maHoaDon);
                return Ok(result);
            }
            catch (BusinessException ex)
            {
                return StatusCode(ex.StatusCode, new { message = ex.Message });
            }
        }

        // POST: api/hoa-don
        // Tạo hóa đơn mới ở trạng thái CHUA_THANH_TOAN
        // Bỏ trống soHoaDon để tự sinh mã, bỏ trống tongTienGoc để tự lấy don_gia của gói
        [HttpPost]
        public async Task<ActionResult<HoaDonDto>> Create(
            [FromBody] CreateHoaDonRequest req)
        {
            try
            {
                var created = await _service.CreateAsync(req);
                return CreatedAtAction(nameof(GetById), new { maHoaDon = created.MaHoaDon }, created);
            }
            catch (BusinessException ex)
            {
                return StatusCode(ex.StatusCode, new { message = ex.Message });
            }
        }

        // PUT: api/hoa-don/1
        // Cập nhật tổng tiền gốc / giảm giá (chỉ khi CHUA_THANH_TOAN và chưa có giao dịch nào)
        [HttpPut("{maHoaDon:int}")]
        public async Task<ActionResult<HoaDonDto>> Update(
            int maHoaDon,
            [FromBody] UpdateHoaDonRequest req)
        {
            try
            {
                var updated = await _service.UpdateAsync(maHoaDon, req);
                return Ok(updated);
            }
            catch (BusinessException ex)
            {
                return StatusCode(ex.StatusCode, new { message = ex.Message });
            }
        }

        // PATCH: api/hoa-don/1/huy
        // Hủy hóa đơn (chuyển CHUA_THANH_TOAN -> DA_HUY nếu chưa phát sinh giao dịch)
        [HttpPatch("{maHoaDon:int}/huy")]
        public async Task<ActionResult<HoaDonDto>> HuyHoaDon(int maHoaDon)
        {
            try
            {
                var updated = await _service.HuyHoaDonAsync(maHoaDon);
                return Ok(updated);
            }
            catch (BusinessException ex)
            {
                return StatusCode(ex.StatusCode, new { message = ex.Message });
            }
        }

        // DELETE: api/hoa-don/1
        // Xóa mềm: chuyển trang_thai_thanh_toan sang DA_HUY để giữ toàn vẹn dữ liệu
        [HttpDelete("{maHoaDon:int}")]
        public async Task<ActionResult<HoaDonDto>> Delete(int maHoaDon)
        {
            try
            {
                var updated = await _service.HuyHoaDonAsync(maHoaDon);
                return Ok(updated);
            }
            catch (BusinessException ex)
            {
                return StatusCode(ex.StatusCode, new { message = ex.Message });
            }
        }
    }
}