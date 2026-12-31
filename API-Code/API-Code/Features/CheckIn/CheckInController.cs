using API_Code.Features.GoiDichVu;
using Microsoft.AspNetCore.Mvc;

namespace API_Code.Features.CheckIn
{
    [ApiController]
    [Route("api/check-in")]
    public class CheckInController : ControllerBase
    {
        private readonly CheckInService _service;

        public CheckInController(CheckInService service)
        {
            _service = service;
        }

        // GET: api/check-in?maHoiVien=1&keyword=HV-2026&phuongThucQuet=MA_QR&hopLe=true&dangTrongPhong=true&tuNgay=2026-12-01&denNgay=2026-12-31&page=1&pageSize=20
        [HttpGet]
        public async Task<ActionResult<PagedResult<CheckInDto>>> GetAll(
            [FromQuery] CheckInFilterRequest filter)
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

        // GET: api/check-in/1
        [HttpGet("{maCheckin:int}")]
        public async Task<ActionResult<CheckInDto>> GetById(int maCheckin)
        {
            try
            {
                var result = await _service.GetByIdAsync(maCheckin);
                return Ok(result);
            }
            catch (BusinessException ex)
            {
                return StatusCode(ex.StatusCode, new { message = ex.Message });
            }
        }

        // POST: api/check-in/qr
        [HttpPost("qr")]
        public async Task<ActionResult<CheckInDto>> CheckInByQr(
            [FromBody] CheckInQrRequest req)
        {
            try
            {
                var created = await _service.CheckInByQrAsync(req);
                return CreatedAtAction(nameof(GetById), new { maCheckin = created.MaCheckin }, created);
            }
            catch (BusinessException ex)
            {
                return StatusCode(ex.StatusCode, new { message = ex.Message });
            }
        }

        // POST: api/check-in/thu-cong
        [HttpPost("thu-cong")]
        public async Task<ActionResult<CheckInDto>> CheckInThuCong(
            [FromBody] CheckInThuCongRequest req)
        {
            try
            {
                var created = await _service.CheckInThuCongAsync(req);
                return CreatedAtAction(nameof(GetById), new { maCheckin = created.MaCheckin }, created);
            }
            catch (BusinessException ex)
            {
                return StatusCode(ex.StatusCode, new { message = ex.Message });
            }
        }

        // PATCH: api/check-in/1/check-out
        // Body có thể gửi {} nếu không cần thêm ghi chú
        [HttpPatch("{maCheckin:int}/check-out")]
        public async Task<ActionResult<CheckInDto>> CheckOut(
            int maCheckin,
            [FromBody] CheckOutRequest req)
        {
            try
            {
                var updated = await _service.CheckOutAsync(maCheckin, req);
                return Ok(updated);
            }
            catch (BusinessException ex)
            {
                return StatusCode(ex.StatusCode, new { message = ex.Message });
            }
        }
    }
}