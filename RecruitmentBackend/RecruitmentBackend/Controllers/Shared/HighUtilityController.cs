using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using RecruitmentBackend.Interfaces;
using RecruitmentBackend.Services;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace RecruitmentBackend.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize(Roles = "Admin")]
    public class HighUtilityController : ControllerBase
    {
        private readonly HighUtilityService _huimService;
        private readonly AuditLogService _auditLogService;

        public HighUtilityController(HighUtilityService huimService, AuditLogService auditLogService)
        {
            _huimService = huimService;
            _auditLogService = auditLogService;
        }

        [HttpPost("train")]
        public async Task<IActionResult> TrainHUIMModel([FromQuery] double minUtility = 100.0)
        {
            await Task.CompletedTask;
            return Conflict(new { status = "scheduled_only", message = "HUIM được hệ thống tự động cập nhật lúc 02:00." });
        }

        [HttpGet("itemsets")]
        public async Task<IActionResult> GetHighUtilityItemsets()
        {
            var result = await _huimService.GetHighUtilityItemsetsAsync();
            if (result.IsSuccess == false)
            {
                return BadRequest(new { status = "error", message = result.Message });
            }
            return Ok(result.Data);
        }

        [HttpPost("recommend")]
        public async Task<IActionResult> RecommendSkills([FromBody] RecommendHUIMSkillsRequest request)
        {
            if (request == null || request.CurrentSkills == null)
            {
                return BadRequest(new { status = "error", message = "Dữ liệu yêu cầu không hợp lệ." });
            }

            var result = await _huimService.RecommendSkillsAsync(request.CurrentSkills, request.TopN);
            if (result.IsSuccess == false)
            {
                return BadRequest(new { status = "error", message = result.Message });
            }
            return Ok(new { status = "success", recommended_skills = result.Data });
        }
    }

    public class RecommendHUIMSkillsRequest
    {
        public List<string> CurrentSkills { get; set; } = new List<string>();
        public int TopN { get; set; } = 5;
    }
}
