using API_Code.Features.GoiDichVu;
using Microsoft.AspNetCore.Mvc;

namespace API_Code.Features.BuoiTap
{
    [ApiController]
    [Route("api/buoi-tap")]
    public class BuoiTapController : ControllerBase
    {
        private readonly BuoiTapService _service;

        public BuoiTapController(BuoiTapService service)
        {
            _service = service;
        }

        // GET: api/buoi-tap?maLichTap=1&maHoiVien=1&maPt=1&danhGiaMin=4&danhGiaMax=5&keyword=Bench&tuNgay=2026-12-01&denNgay=2026-12-31&page=1&pageSize=20
        [HttpGet]
        public async Task<ActionResult<PagedResult<BuoiTapDto>>> GetAll(
            [FromQuery] BuoiTapFilterRequest filter)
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

        // GET: api/buoi-tap/1
        [HttpGet("{maBuoiTap:int}")]
        public async Task<ActionResult<BuoiTapDto>> GetById(int maBuoiTap)
        {
            try
            {
                var result = await _service.GetByIdAsync(maBuoiTap);
                return Ok(result);
            }
            catch (BusinessException ex)
            {
                return StatusCode(ex.StatusCode, new { message = ex.Message });
            }
        }

        // GET: api/buoi-tap/lich-tap/1
        // Lấy nhật ký buổi tập theo mã lịch tập PT (quan hệ 1-1)
        [HttpGet("lich-tap/{maLichTap:int}")]
        public async Task<ActionResult<BuoiTapDto>> GetByLichTap(int maLichTap)
        {
            try
            {
                var result = await _service.GetByLichTapAsync(maLichTap);
                return Ok(result);
            }
            catch (BusinessException ex)
            {
                return StatusCode(ex.StatusCode, new { message = ex.Message });
            }
        }

        // POST: api/buoi-tap
        // Tạo nhật ký buổi tập mới (chỉ cho lịch DA_XAC_NHAN hoặc HOAN_THANH chưa có nhật ký)
        [HttpPost]
        public async Task<ActionResult<BuoiTapDto>> Create(
            [FromBody] CreateBuoiTapRequest req)
        {
            try
            {
                var created = await _service.CreateAsync(req);
                return CreatedAtAction(nameof(GetById), new { maBuoiTap = created.MaBuoiTap }, created);
            }
            catch (BusinessException ex)
            {
                return StatusCode(ex.StatusCode, new { message = ex.Message });
            }
        }

        // PUT: api/buoi-tap/1
        // Cập nhật thời gian điểm danh, nội dung bài tập, ghi chú của PT và đánh giá sao
        [HttpPut("{maBuoiTap:int}")]
        public async Task<ActionResult<BuoiTapDto>> Update(
            int maBuoiTap,
            [FromBody] UpdateBuoiTapRequest req)
        {
            try
            {
                var updated = await _service.UpdateAsync(maBuoiTap, req);
                return Ok(updated);
            }
            catch (BusinessException ex)
            {
                return StatusCode(ex.StatusCode, new { message = ex.Message });
            }
        }

        // PATCH: api/buoi-tap/1/danh-gia
        // Đánh giá sao nhanh (1..5) cho buổi tập
        [HttpPatch("{maBuoiTap:int}/danh-gia")]
        public async Task<ActionResult<BuoiTapDto>> DanhGia(
            int maBuoiTap,
            [FromBody] DanhGiaBuoiTapRequest req)
        {
            try
            {
                var updated = await _service.DanhGiaAsync(maBuoiTap, req);
                return Ok(updated);
            }
            catch (BusinessException ex)
            {
                return StatusCode(ex.StatusCode, new { message = ex.Message });
            }
        }

        // DELETE: api/buoi-tap/1
        // Xóa nhật ký buổi tập (trả 204 No Content khi xóa thành công)
        [HttpDelete("{maBuoiTap:int}")]
        public async Task<IActionResult> Delete(int maBuoiTap)
        {
            try
            {
                await _service.DeleteAsync(maBuoiTap);
                return NoContent();
            }
            catch (BusinessException ex)
            {
                return StatusCode(ex.StatusCode, new { message = ex.Message });
            }
        }
    }
}