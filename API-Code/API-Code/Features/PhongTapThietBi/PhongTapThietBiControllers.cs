using API_Code.Features.GoiDichVu;
using Microsoft.AspNetCore.Mvc;

namespace API_Code.Features.PhongTapThietBi
{
    [ApiController]
    [Route("api/phong-tap-thiet-bi")]
    public class PhongTapThietBiController : ControllerBase
    {
        private readonly PhongTapThietBiService _service;

        public PhongTapThietBiController(PhongTapThietBiService service)
        {
            _service = service;
        }

        // GET: api/phong-tap-thiet-bi?keyword=Yoga&phanLoai=PHONG_TAP&trangThai=HOAT_DONG&page=1&pageSize=20
        [HttpGet]
        public async Task<ActionResult<PagedResult<PhongTapThietBiDto>>> GetAll(
            [FromQuery] PhongTapThietBiFilterRequest filter)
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

        // GET: api/phong-tap-thiet-bi/1
        [HttpGet("{maCoSo:int}")]
        public async Task<ActionResult<PhongTapThietBiDto>> GetById(int maCoSo)
        {
            try
            {
                var result = await _service.GetByIdAsync(maCoSo);
                return Ok(result);
            }
            catch (BusinessException ex)
            {
                return StatusCode(ex.StatusCode, new { message = ex.Message });
            }
        }

        // POST: api/phong-tap-thiet-bi
        [HttpPost]
        public async Task<ActionResult<PhongTapThietBiDto>> Create(
            [FromBody] CreatePhongTapThietBiRequest req)
        {
            try
            {
                var created = await _service.CreateAsync(req);
                return CreatedAtAction(nameof(GetById), new { maCoSo = created.MaCoSo }, created);
            }
            catch (BusinessException ex)
            {
                return StatusCode(ex.StatusCode, new { message = ex.Message });
            }
        }

        // PUT: api/phong-tap-thiet-bi/1
        [HttpPut("{maCoSo:int}")]
        public async Task<ActionResult<PhongTapThietBiDto>> Update(
            int maCoSo,
            [FromBody] UpdatePhongTapThietBiRequest req)
        {
            try
            {
                var updated = await _service.UpdateAsync(maCoSo, req);
                return Ok(updated);
            }
            catch (BusinessException ex)
            {
                return StatusCode(ex.StatusCode, new { message = ex.Message });
            }
        }

        // PATCH: api/phong-tap-thiet-bi/1/trang-thai
        // Đổi trạng thái sang HOAT_DONG, BAO_TRI hoặc HONG
        [HttpPatch("{maCoSo:int}/trang-thai")]
        public async Task<ActionResult<PhongTapThietBiDto>> UpdateTrangThai(
            int maCoSo,
            [FromBody] UpdateTrangThaiCoSoRequest req)
        {
            try
            {
                var updated = await _service.SetTrangThaiAsync(maCoSo, req.TrangThai);
                return Ok(updated);
            }
            catch (BusinessException ex)
            {
                return StatusCode(ex.StatusCode, new { message = ex.Message });
            }
        }

        // DELETE: api/phong-tap-thiet-bi/1
        // Xóa mềm: chuyển trang_thai sang BAO_TRI để không gãy khóa ngoại lịch tập PT
        [HttpDelete("{maCoSo:int}")]
        public async Task<ActionResult<PhongTapThietBiDto>> SetBaoTri(int maCoSo)
        {
            try
            {
                var updated = await _service.SetTrangThaiAsync(maCoSo, "BAO_TRI");
                return Ok(updated);
            }
            catch (BusinessException ex)
            {
                return StatusCode(ex.StatusCode, new { message = ex.Message });
            }
        }
    }
}