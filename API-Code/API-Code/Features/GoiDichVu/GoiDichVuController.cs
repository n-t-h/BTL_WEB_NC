using Microsoft.AspNetCore.Mvc;

namespace API_Code.Features.GoiDichVu
{
    [ApiController]
    [Route("api/goi-dich-vu")]
    public class GoiDichVuController : ControllerBase
    {
        private readonly GoiDichVuService _service;

        public GoiDichVuController(GoiDichVuService service)
        {
            _service = service;
        }

        // GET: api/goi-dich-vu
        [HttpGet]
        public async Task<ActionResult<List<GoiDichVuDto>>> GetAll(
            [FromQuery] bool? chiDangApDung,
            [FromQuery] string? loaiGoi,
            [FromQuery] string? keyword,
            [FromQuery] string vaiTro = "ADMIN") // Tạm để test Swagger khi chưa gắn JWT (thử nhập HOI_VIEN để so sánh)
        {
            try
            {
                var result = await _service.GetAllAsync(vaiTro, chiDangApDung, loaiGoi, keyword);
                return Ok(result);
            }
            catch (BusinessException ex)
            {
                return StatusCode(ex.StatusCode, new { message = ex.Message });
            }
        }

        // GET: api/goi-dich-vu/1
        [HttpGet("{maGoi:int}")]
        public async Task<ActionResult<GoiDichVuDto>> GetById(
            int maGoi,
            [FromQuery] string vaiTro = "ADMIN") // Tạm để test Swagger khi chưa gắn JWT
        {
            try
            {
                var result = await _service.GetByIdAsync(maGoi, vaiTro);
                return Ok(result);
            }
            catch (BusinessException ex)
            {
                return StatusCode(ex.StatusCode, new { message = ex.Message });
            }
        }

        // POST: api/goi-dich-vu
        [HttpPost]
        public async Task<ActionResult<GoiDichVuDto>> Create(
            [FromBody] CreateGoiDichVuRequest req,
            [FromQuery] int maNguoiThucHien = 1) // Tạm dùng 1 (admin01) để ghi Audit Log
        {
            try
            {
                var created = await _service.CreateAsync(req, maNguoiThucHien);
                return CreatedAtAction(nameof(GetById), new { maGoi = created.MaGoi }, created);
            }
            catch (BusinessException ex)
            {
                return StatusCode(ex.StatusCode, new { message = ex.Message });
            }
        }

        // PUT: api/goi-dich-vu/1
        [HttpPut("{maGoi:int}")]
        public async Task<ActionResult<GoiDichVuDto>> Update(
            int maGoi,
            [FromBody] UpdateGoiDichVuRequest req,
            [FromQuery] int maNguoiThucHien = 1) // Tạm dùng 1 (admin01)
        {
            try
            {
                var updated = await _service.UpdateAsync(maGoi, req, maNguoiThucHien);
                return Ok(updated);
            }
            catch (BusinessException ex)
            {
                return StatusCode(ex.StatusCode, new { message = ex.Message });
            }
        }

        // PATCH: api/goi-dich-vu/1/trang-thai
        [HttpPatch("{maGoi:int}/trang-thai")]
        public async Task<ActionResult<GoiDichVuDto>> SetTrangThai(
            int maGoi,
            [FromBody] ThayDoiTrangThaiGoiRequest req,
            [FromQuery] int maNguoiThucHien = 1) // Tạm dùng 1 (admin01)
        {
            try
            {
                var updated = await _service.SetTrangThaiAsync(maGoi, req.DangApDung, req.LyDo, maNguoiThucHien);
                return Ok(updated);
            }
            catch (BusinessException ex)
            {
                return StatusCode(ex.StatusCode, new { message = ex.Message });
            }
        }

        // DELETE: api/goi-dich-vu/1 (xóa mềm -> chuyển dang_ap_dung = 0)
        [HttpDelete("{maGoi:int}")]
        public async Task<ActionResult<GoiDichVuDto>> NgungApDung(
            int maGoi,
            [FromQuery] string? lyDo,
            [FromQuery] int maNguoiThucHien = 1) // Tạm dùng 1 (admin01)
        {
            try
            {
                var reason = string.IsNullOrWhiteSpace(lyDo) ? "Ngừng áp dụng gói dịch vụ" : lyDo;
                var updated = await _service.SetTrangThaiAsync(maGoi, false, reason, maNguoiThucHien);
                return Ok(updated);
            }
            catch (BusinessException ex)
            {
                return StatusCode(ex.StatusCode, new { message = ex.Message });
            }
        }
    }
}