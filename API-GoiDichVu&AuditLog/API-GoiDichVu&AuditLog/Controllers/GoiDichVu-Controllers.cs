using API_GoiDichVu_AuditLog.Models;
using API_GoiDichVu_AuditLog.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API_GoiDichVu_AuditLog.Controllers
{
    [Route("api/goi-dich-vu")]
    [ApiController]
    public class GoiDichVuController : ControllerBase
    {
        private readonly GoiDichVuService _service;

        public GoiDichVuController(GoiDichVuService service)
        {
            _service = service;
        }

        // GET: api/goi-dich-vu?dang_ap_dung=true&loai_goi=COMBO_PT
        [HttpGet]
        public async Task<IActionResult> GetAll([FromQuery(Name = "dang_ap_dung")] bool? dangApDung,
                                                [FromQuery(Name = "loai_goi")] string? loaiGoi)
        {
            var data = await _service.GetAllAsync(dangApDung, loaiGoi);
            return Ok(data);
        }

        // GET: api/goi-dich-vu/1
        [HttpGet("{id:int}")]
        public async Task<IActionResult> GetById(int id)
        {
            var item = await _service.GetByIdAsync(id);
            if (item == null) return NotFound(new { message = "Không tìm thấy gói dịch vụ" });
            return Ok(item);
        }

        // POST: api/goi-dich-vu (Chỉ ADMIN)
        [HttpPost]
        [Authorize(Roles = "ADMIN")]
        public async Task<IActionResult> Create([FromBody] CreateUpdateGoiDichVuRequest req)
        {
            var newId = await _service.CreateAsync(req);
            return CreatedAtAction(nameof(GetById), new { id = newId }, new { ma_goi = newId, message = "Thêm gói thành công" });
        }

        // PUT: api/goi-dich-vu/1 (Chỉ ADMIN)
        [HttpPut("{id:int}")]
        [Authorize(Roles = "ADMIN")]
        public async Task<IActionResult> Update(int id, [FromBody] CreateUpdateGoiDichVuRequest req)
        {
            var ok = await _service.UpdateAsync(id, req);
            if (!ok) return NotFound(new { message = "Không tìm thấy gói dịch vụ" });
            return Ok(new { message = "Cập nhật gói thành công" });
        }

        // PATCH: api/goi-dich-vu/1/trang-thai (Chỉ ADMIN)
        [HttpPatch("{id:int}/trang-thai")]
        [Authorize(Roles = "ADMIN")]
        public async Task<IActionResult> UpdateTrangThai(int id, [FromBody] UpdateTrangThaiGoiRequest req)
        {
            var ok = await _service.UpdateTrangThaiAsync(id, req.DangApDung);
            if (!ok) return NotFound(new { message = "Không tìm thấy gói dịch vụ" });
            return Ok(new { message = req.DangApDung ? "Đã mở bán lại gói" : "Đã ngừng áp dụng gói" });
        }

        // GET: api/goi-dich-vu/audit-log (Chỉ ADMIN)
        [HttpGet("audit-log")]
        [Authorize(Roles = "ADMIN")]
        public async Task<IActionResult> GetAuditLog([FromQuery(Name = "ma_the_tap")] int? maTheTap,
                                                     [FromQuery(Name = "loai_thao_tac")] string? loaiThaoTac)
        {
            var logs = await _service.GetAuditLogAsync(maTheTap, loaiThaoTac);
            return Ok(logs);
        }
    }
}