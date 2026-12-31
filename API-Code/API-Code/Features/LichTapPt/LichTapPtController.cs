using API_Code.Features.GoiDichVu;
using Microsoft.AspNetCore.Mvc;

namespace API_Code.Features.LichTapPt
{
    [ApiController]
    [Route("api/lich-tap-pt")]
    public class LichTapPtController : ControllerBase
    {
        private readonly LichTapPtService _service;

        public LichTapPtController(LichTapPtService service)
        {
            _service = service;
        }

        // GET: api/lich-tap-pt?maHoiVien=1&maPt=1&maCoSo=1&trangThai=CHO_DUYET&keyword=HV-2026&tuNgay=2026-12-01&denNgay=2026-12-31&page=1&pageSize=20
        [HttpGet]
        public async Task<ActionResult<PagedResult<LichTapPtDto>>> GetAll(
            [FromQuery] LichTapPtFilterRequest filter)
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

        // GET: api/lich-tap-pt/1
        [HttpGet("{maLichTap:int}")]
        public async Task<ActionResult<LichTapPtDto>> GetById(int maLichTap)
        {
            try
            {
                var result = await _service.GetByIdAsync(maLichTap);
                return Ok(result);
            }
            catch (BusinessException ex)
            {
                return StatusCode(ex.StatusCode, new { message = ex.Message });
            }
        }

        // POST: api/lich-tap-pt
        // Tạo lịch tập PT mới ở trạng thái CHO_DUYET (có kiểm tra thẻ còn buổi PT & chống trùng lịch)
        [HttpPost]
        public async Task<ActionResult<LichTapPtDto>> Create(
            [FromBody] CreateLichTapPtRequest req)
        {
            try
            {
                var created = await _service.CreateAsync(req);
                return CreatedAtAction(nameof(GetById), new { maLichTap = created.MaLichTap }, created);
            }
            catch (BusinessException ex)
            {
                return StatusCode(ex.StatusCode, new { message = ex.Message });
            }
        }

        // PUT: api/lich-tap-pt/1
        // Cập nhật PT, phòng tập/thiết bị hoặc khung giờ khi lịch chưa hoàn thành/hủy
        [HttpPut("{maLichTap:int}")]
        public async Task<ActionResult<LichTapPtDto>> Update(
            int maLichTap,
            [FromBody] UpdateLichTapPtRequest req)
        {
            try
            {
                var updated = await _service.UpdateAsync(maLichTap, req);
                return Ok(updated);
            }
            catch (BusinessException ex)
            {
                return StatusCode(ex.StatusCode, new { message = ex.Message });
            }
        }

        // PATCH: api/lich-tap-pt/1/xac-nhan
        // Chuyển trạng thái CHO_DUYET -> DA_XAC_NHAN
        [HttpPatch("{maLichTap:int}/xac-nhan")]
        public async Task<ActionResult<LichTapPtDto>> XacNhan(int maLichTap)
        {
            try
            {
                var updated = await _service.XacNhanAsync(maLichTap);
                return Ok(updated);
            }
            catch (BusinessException ex)
            {
                return StatusCode(ex.StatusCode, new { message = ex.Message });
            }
        }

        // PATCH: api/lich-tap-pt/1/hoan-thanh
        // Chuyển DA_XAC_NHAN -> HOAN_THANH và tự trừ 1 so_buoi_con_lai trên thẻ tập
        // Body có thể gửi {} để tự chọn thẻ tập DANG_HOAT_DONG còn buổi PT gần hết hạn nhất
        [HttpPatch("{maLichTap:int}/hoan-thanh")]
        public async Task<ActionResult<LichTapPtDto>> HoanThanh(
            int maLichTap,
            [FromBody] HoanThanhLichTapPtRequest req)
        {
            try
            {
                var updated = await _service.HoanThanhAsync(maLichTap, req);
                return Ok(updated);
            }
            catch (BusinessException ex)
            {
                return StatusCode(ex.StatusCode, new { message = ex.Message });
            }
        }

        // PATCH: api/lich-tap-pt/1/huy
        // Hủy lịch bằng JSON body (body có thể gửi {} nếu không nhập lý do)
        [HttpPatch("{maLichTap:int}/huy")]
        public async Task<ActionResult<LichTapPtDto>> HuyLich(
            int maLichTap,
            [FromBody] HuyLichTapPtRequest req)
        {
            try
            {
                var updated = await _service.HuyLichAsync(maLichTap, req);
                return Ok(updated);
            }
            catch (BusinessException ex)
            {
                return StatusCode(ex.StatusCode, new { message = ex.Message });
            }
        }

        // DELETE: api/lich-tap-pt/1?lyDoHuy=Khach+ban+dot+xuat
        // Xóa mềm: chuyển trang_thai sang DA_HUY để giữ toàn vẹn dữ liệu
        [HttpDelete("{maLichTap:int}")]
        public async Task<ActionResult<LichTapPtDto>> Delete(
            int maLichTap,
            [FromQuery] string? lyDoHuy = null)
        {
            try
            {
                var updated = await _service.HuyLichAsync(maLichTap, new HuyLichTapPtRequest
                {
                    LyDoHuy = lyDoHuy
                });
                return Ok(updated);
            }
            catch (BusinessException ex)
            {
                return StatusCode(ex.StatusCode, new { message = ex.Message });
            }
        }
    }
}