using API_Code.Features.GoiDichVu;
using Microsoft.AspNetCore.Mvc;

namespace API_Code.Features.TheTap
{
    [ApiController]
    [Route("api/the-tap")]
    public class TheTapController : ControllerBase
    {
        private readonly TheTapService _service;

        public TheTapController(TheTapService service)
        {
            _service = service;
        }

        // GET: api/the-tap?maHoiVien=1&maGoi=1&trangThai=DANG_HOAT_DONG&keyword=HV-2026&page=1&pageSize=20
        [HttpGet]
        public async Task<ActionResult<PagedResult<TheTapDto>>> GetAll(
            [FromQuery] TheTapFilterRequest filter)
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

        // GET: api/the-tap/1
        [HttpGet("{maTheTap:int}")]
        public async Task<ActionResult<TheTapDto>> GetById(int maTheTap)
        {
            try
            {
                var result = await _service.GetByIdAsync(maTheTap);
                return Ok(result);
            }
            catch (BusinessException ex)
            {
                return StatusCode(ex.StatusCode, new { message = ex.Message });
            }
        }

        // POST: api/the-tap?maNguoiThucHien=1
        // Ghi audit log: TAO_MOI
        [HttpPost]
        public async Task<ActionResult<TheTapDto>> Create(
            [FromBody] CreateTheTapRequest req,
            [FromQuery] int maNguoiThucHien = 1)
        {
            try
            {
                var created = await _service.CreateAsync(req, maNguoiThucHien);
                return CreatedAtAction(nameof(GetById), new { maTheTap = created.MaTheTap }, created);
            }
            catch (BusinessException ex)
            {
                return StatusCode(ex.StatusCode, new { message = ex.Message });
            }
        }

        // PATCH: api/the-tap/1/kich-hoat?maNguoiThucHien=1
        // Body có thể gửi {} để dùng ngày hôm nay và lý do mặc định
        [HttpPatch("{maTheTap:int}/kich-hoat")]
        public async Task<ActionResult<TheTapDto>> KichHoat(
            int maTheTap,
            [FromBody] KichHoatTheTapRequest req,
            [FromQuery] int maNguoiThucHien = 1)
        {
            try
            {
                var updated = await _service.KichHoatAsync(maTheTap, req, maNguoiThucHien);
                return Ok(updated);
            }
            catch (BusinessException ex)
            {
                return StatusCode(ex.StatusCode, new { message = ex.Message });
            }
        }

        // PATCH: api/the-tap/1/gia-han?maNguoiThucHien=1
        // Ghi audit log: GIA_HAN
        [HttpPatch("{maTheTap:int}/gia-han")]
        public async Task<ActionResult<TheTapDto>> GiaHan(
            int maTheTap,
            [FromBody] GiaHanTheTapRequest req,
            [FromQuery] int maNguoiThucHien = 1)
        {
            try
            {
                var updated = await _service.GiaHanAsync(maTheTap, req, maNguoiThucHien);
                return Ok(updated);
            }
            catch (BusinessException ex)
            {
                return StatusCode(ex.StatusCode, new { message = ex.Message });
            }
        }

        // PATCH: api/the-tap/1/bao-luu?maNguoiThucHien=1
        // Ghi audit log: BAO_LUU (tamDung = true để bảo lưu, false để mở lại)
        [HttpPatch("{maTheTap:int}/bao-luu")]
        public async Task<ActionResult<TheTapDto>> BaoLuu(
            int maTheTap,
            [FromBody] BaoLuuTheTapRequest req,
            [FromQuery] int maNguoiThucHien = 1)
        {
            try
            {
                var updated = await _service.BaoLuuAsync(maTheTap, req, maNguoiThucHien);
                return Ok(updated);
            }
            catch (BusinessException ex)
            {
                return StatusCode(ex.StatusCode, new { message = ex.Message });
            }
        }

        // PATCH: api/the-tap/1/nang-cap?maNguoiThucHien=1
        // Ghi audit log: NANG_CAP
        [HttpPatch("{maTheTap:int}/nang-cap")]
        public async Task<ActionResult<TheTapDto>> NangCap(
            int maTheTap,
            [FromBody] NangCapTheTapRequest req,
            [FromQuery] int maNguoiThucHien = 1)
        {
            try
            {
                var updated = await _service.NangCapAsync(maTheTap, req, maNguoiThucHien);
                return Ok(updated);
            }
            catch (BusinessException ex)
            {
                return StatusCode(ex.StatusCode, new { message = ex.Message });
            }
        }

        // DELETE: api/the-tap/1?lyDo=Khach+yeu+cau+huy&maNguoiThucHien=1
        // Xóa mềm: đổi trang_thai về HET_HAN và ghi audit log: HUY_THE
        [HttpDelete("{maTheTap:int}")]
        public async Task<ActionResult<TheTapDto>> HuyThe(
            int maTheTap,
            [FromQuery] string? lyDo = null,
            [FromQuery] int maNguoiThucHien = 1)
        {
            try
            {
                var updated = await _service.HuyTheAsync(maTheTap, lyDo, maNguoiThucHien);
                return Ok(updated);
            }
            catch (BusinessException ex)
            {
                return StatusCode(ex.StatusCode, new { message = ex.Message });
            }
        }
    }
}