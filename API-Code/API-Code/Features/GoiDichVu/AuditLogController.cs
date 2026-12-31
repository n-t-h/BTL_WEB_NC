using Microsoft.AspNetCore.Mvc;

namespace API_Code.Features.GoiDichVu
{
    [ApiController]
    [Route("api/audit-log")]
    // Sau này gắn [Authorize(Roles = "ADMIN")] khi tích hợp JWT
    public class AuditLogController : ControllerBase
    {
        private readonly GoiDichVuService _service;

        public AuditLogController(GoiDichVuService service)
        {
            _service = service;
        }

        // GET: api/audit-log?maGoi=1&loaiThaoTac=SUA_GOI&tuNgay=2026-12-01&denNgay=2026-12-31&page=1&pageSize=20
        // Các giá trị loaiThaoTac hợp lệ:
        //   Thẻ tập: TAO_MOI, GIA_HAN, BAO_LUU, NANG_CAP, HUY_THE
        //   Gói DV:  TAO_GOI, SUA_GOI, NGUNG_GOI, KICH_HOAT_GOI
        [HttpGet]
        public async Task<ActionResult<PagedResult<AuditLogResponseDto>>> GetLogs(
            [FromQuery] AuditLogFilterRequest filter)
        {
            try
            {
                var result = await _service.GetAuditLogsAsync(filter);
                return Ok(result);
            }
            catch (BusinessException ex)
            {
                return StatusCode(ex.StatusCode, new { message = ex.Message });
            }
        }

        // GET: api/audit-log/goi/1?page=1&pageSize=20
        [HttpGet("goi/{maGoi:int}")]
        public async Task<ActionResult<PagedResult<AuditLogResponseDto>>> GetByGoi(
            int maGoi,
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 20)
        {
            try
            {
                var filter = new AuditLogFilterRequest
                {
                    MaGoi = maGoi,
                    Page = page,
                    PageSize = pageSize
                };
                var result = await _service.GetAuditLogsAsync(filter);
                return Ok(result);
            }
            catch (BusinessException ex)
            {
                return StatusCode(ex.StatusCode, new { message = ex.Message });
            }
        }

        // GET: api/audit-log/the-tap/1?page=1&pageSize=20  
        [HttpGet("the-tap/{maTheTap:int}")]
        public async Task<ActionResult<PagedResult<AuditLogResponseDto>>> GetByTheTap(
            int maTheTap,
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 20)
        {
            try
            {
                var filter = new AuditLogFilterRequest
                {
                    MaTheTap = maTheTap,
                    Page = page,
                    PageSize = pageSize
                };
                var result = await _service.GetAuditLogsAsync(filter);
                return Ok(result);
            }
            catch (BusinessException ex)
            {
                return StatusCode(ex.StatusCode, new { message = ex.Message });
            }
        }
    }
}