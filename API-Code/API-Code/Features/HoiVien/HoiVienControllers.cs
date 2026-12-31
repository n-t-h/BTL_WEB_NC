using API_Code.Features.GoiDichVu;
using Microsoft.AspNetCore.Mvc;

namespace API_Code.Features.HoiVien
{
    [ApiController]
    [Route("api/hoi-vien")]
    public class HoiVienController : ControllerBase
    {
        private readonly HoiVienService _service;

        public HoiVienController(HoiVienService service)
        {
            _service = service;
        }

        // GET: api/hoi-vien?keyword=HV-2026&trangThaiHoatDong=true&page=1&pageSize=20
        [HttpGet]
        public async Task<ActionResult<PagedResult<HoiVienDto>>> GetAll(
            [FromQuery] HoiVienFilterRequest filter)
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

        // GET: api/hoi-vien/1
        [HttpGet("{maHoiVien:int}")]
        public async Task<ActionResult<HoiVienDto>> GetById(int maHoiVien)
        {
            try
            {
                var result = await _service.GetByIdAsync(maHoiVien);
                return Ok(result);
            }
            catch (BusinessException ex)
            {
                return StatusCode(ex.StatusCode, new { message = ex.Message });
            }
        }

        // GET: api/hoi-vien/ma-the/HV-2026-001
        [HttpGet("ma-the/{maTheCode}")]
        public async Task<ActionResult<HoiVienDto>> GetByMaTheCode(string maTheCode)
        {
            try
            {
                var result = await _service.GetByMaTheCodeAsync(maTheCode);
                return Ok(result);
            }
            catch (BusinessException ex)
            {
                return StatusCode(ex.StatusCode, new { message = ex.Message });
            }
        }

        // GET: api/hoi-vien/qr/{maQrToken}
        [HttpGet("qr/{maQrToken}")]
        public async Task<ActionResult<HoiVienDto>> GetByQrToken(string maQrToken)
        {
            try
            {
                var result = await _service.GetByQrTokenAsync(maQrToken);
                return Ok(result);
            }
            catch (BusinessException ex)
            {
                return StatusCode(ex.StatusCode, new { message = ex.Message });
            }
        }

        // POST: api/hoi-vien
        [HttpPost]
        public async Task<ActionResult<HoiVienDto>> Create([FromBody] CreateHoiVienRequest req)
        {
            try
            {
                var created = await _service.CreateAsync(req);
                return CreatedAtAction(nameof(GetById), new { maHoiVien = created.MaHoiVien }, created);
            }
            catch (BusinessException ex)
            {
                return StatusCode(ex.StatusCode, new { message = ex.Message });
            }
        }

        // PUT: api/hoi-vien/1
        [HttpPut("{maHoiVien:int}")]
        public async Task<ActionResult<HoiVienDto>> Update(
            int maHoiVien,
            [FromBody] UpdateHoiVienRequest req)
        {
            try
            {
                var updated = await _service.UpdateAsync(maHoiVien, req);
                return Ok(updated);
            }
            catch (BusinessException ex)
            {
                return StatusCode(ex.StatusCode, new { message = ex.Message });
            }
        }

        // PATCH: api/hoi-vien/1/cap-lai-qr
        [HttpPatch("{maHoiVien:int}/cap-lai-qr")]
        public async Task<ActionResult<HoiVienDto>> RegenerateQr(int maHoiVien)
        {
            try
            {
                var updated = await _service.RegenerateQrAsync(maHoiVien);
                return Ok(updated);
            }
            catch (BusinessException ex)
            {
                return StatusCode(ex.StatusCode, new { message = ex.Message });
            }
        }
    }
}