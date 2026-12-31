using API_Code.Features.GoiDichVu;
using Microsoft.AspNetCore.Mvc;

namespace API_Code.Features.HuanLuyenVien
{
    [ApiController]
    [Route("api/huan-luyen-vien")]
    public class HuanLuyenVienController : ControllerBase
    {
        private readonly HuanLuyenVienService _service;

        public HuanLuyenVienController(HuanLuyenVienService service)
        {
            _service = service;
        }

        // GET: api/huan-luyen-vien?keyword=Yoga&trangThai=SAN_SANG&giaMin=200000&giaMax=500000&page=1&pageSize=20
        [HttpGet]
        public async Task<ActionResult<PagedResult<HuanLuyenVienDto>>> GetAll(
            [FromQuery] HuanLuyenVienFilterRequest filter)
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

        // GET: api/huan-luyen-vien/1
        [HttpGet("{maPt:int}")]
        public async Task<ActionResult<HuanLuyenVienDto>> GetById(int maPt)
        {
            try
            {
                var result = await _service.GetByIdAsync(maPt);
                return Ok(result);
            }
            catch (BusinessException ex)
            {
                return StatusCode(ex.StatusCode, new { message = ex.Message });
            }
        }

        // POST: api/huan-luyen-vien
        [HttpPost]
        public async Task<ActionResult<HuanLuyenVienDto>> Create(
            [FromBody] CreateHuanLuyenVienRequest req)
        {
            try
            {
                var created = await _service.CreateAsync(req);
                return CreatedAtAction(nameof(GetById), new { maPt = created.MaPt }, created);
            }
            catch (BusinessException ex)
            {
                return StatusCode(ex.StatusCode, new { message = ex.Message });
            }
        }

        // PUT: api/huan-luyen-vien/1
        [HttpPut("{maPt:int}")]
        public async Task<ActionResult<HuanLuyenVienDto>> Update(
            int maPt,
            [FromBody] UpdateHuanLuyenVienRequest req)
        {
            try
            {
                var updated = await _service.UpdateAsync(maPt, req);
                return Ok(updated);
            }
            catch (BusinessException ex)
            {
                return StatusCode(ex.StatusCode, new { message = ex.Message });
            }
        }

        // PATCH: api/huan-luyen-vien/1/trang-thai
        [HttpPatch("{maPt:int}/trang-thai")]
        public async Task<ActionResult<HuanLuyenVienDto>> UpdateTrangThai(
            int maPt,
            [FromBody] UpdateTrangThaiPtRequest req)
        {
            try
            {
                var updated = await _service.SetTrangThaiAsync(maPt, req.TrangThai);
                return Ok(updated);
            }
            catch (BusinessException ex)
            {
                return StatusCode(ex.StatusCode, new { message = ex.Message });
            }
        }

        // DELETE: api/huan-luyen-vien/1
        // Xóa mềm: chuyển trang_thai sang NGHI_VIEC để không gãy khóa ngoại lịch tập PT
        [HttpDelete("{maPt:int}")]
        public async Task<ActionResult<HuanLuyenVienDto>> SetNghiViec(int maPt)
        {
            try
            {
                var updated = await _service.SetTrangThaiAsync(maPt, "NGHI_VIEC");
                return Ok(updated);
            }
            catch (BusinessException ex)
            {
                return StatusCode(ex.StatusCode, new { message = ex.Message });
            }
        }
    }
}