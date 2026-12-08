using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using RecruitmentBackend.Data;
using RecruitmentBackend.DTOs.Requests;
using RecruitmentBackend.DTOs.Responses;
using RecruitmentBackend.Models;
using RecruitmentBackend.Services;
using RecruitmentBackend.Utilities;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace RecruitmentBackend.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [ApiExplorerSettings(IgnoreApi = true)]
    [Authorize(Roles = "Admin")]
    public class SkillsController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly SkillDiscoveryService _skillDiscoveryService;

        public SkillsController(AppDbContext context, SkillDiscoveryService skillDiscoveryService)
        {
            _context = context;
            _skillDiscoveryService = skillDiscoveryService;
        }

        public class CreateSkillRequest
        {
            [Required(ErrorMessage = "Tên kỹ năng không được để trống.")]
            [StringLength(100, ErrorMessage = "Tên kỹ năng tối đa 100 ký tự.")]
            public string Name { get; set; } = string.Empty;

            public bool IsApproved { get; set; } = true;

            public List<string>? Aliases { get; set; }
        }

        public class ApproveSkillRequest
        {
            public bool IsApproved { get; set; } = true;
        }

        [HttpGet]
        [AllowAnonymous]
        public async Task<IActionResult> GetSkills()
        {
            var skills = await _context.Skills
                .AsNoTracking()
                .Where(s => s.IsApproved)
                .OrderBy(s => s.Name)
                .Select(skill => new SkillTaxonomyResponse
                {
                    Id = skill.Id,
                    Name = skill.Name,
                    IsApproved = skill.IsApproved,
                    Aliases = skill.Aliases
                        .OrderBy(alias => alias.Alias)
                        .Select(alias => new SkillAliasResponse
                        {
                            Id = alias.SkillAliasID,
                            Alias = alias.Alias
                        })
                        .ToList()
                })
                .ToListAsync();
            return Ok(skills);
        }

        [HttpGet("manage")]
        public async Task<IActionResult> GetAllSkillsForAdmin()
        {
            var skills = await _context.Skills
                .AsNoTracking()
                .OrderByDescending(s => s.IsApproved)
                .ThenBy(s => s.Name)
                .Select(skill => new SkillTaxonomyResponse
                {
                    Id = skill.Id,
                    Name = skill.Name,
                    IsApproved = skill.IsApproved,
                    Aliases = skill.Aliases
                        .OrderBy(alias => alias.Alias)
                        .Select(alias => new SkillAliasResponse
                        {
                            Id = alias.SkillAliasID,
                            Alias = alias.Alias
                        })
                        .ToList()
                })
                .ToListAsync();

            return Ok(skills);
        }

        [HttpPost]
        public async Task<IActionResult> CreateSkill([FromBody] CreateSkillRequest request)
        {
            var name = request?.Name?.Trim() ?? string.Empty;
            var normalizedName = SkillTaxonomyNormalizer.NormalizeKey(name);
            if (normalizedName.Length == 0)
            {
                return BadRequest(new { message = "Tên kỹ năng không được để trống." });
            }

            var existingSkills = await _context.Skills
                .AsNoTracking()
                .Select(item => new { item.Id, item.Name })
                .ToListAsync();
            if (existingSkills.Any(item => SkillTaxonomyNormalizer.NormalizeKey(item.Name) == normalizedName))
            {
                return BadRequest(new { message = $"Kỹ năng \"{name}\" đã tồn tại trong từ điển." });
            }

            var existingAliases = await _context.SkillAliases
                .AsNoTracking()
                .Select(item => item.NormalizedAlias)
                .ToListAsync();
            var existingAliasSet = new HashSet<string>(existingAliases, StringComparer.OrdinalIgnoreCase);

            if (existingAliasSet.Contains(normalizedName))
            {
                return BadRequest(new { message = $"\"{name}\" đang là bí danh của một kỹ năng khác." });
            }

            var skill = new Skill
            {
                Name = name,
                IsApproved = request?.IsApproved ?? true
            };

            _context.Skills.Add(skill);
            await _context.SaveChangesAsync();

            var createdAliases = new List<SkillAliasResponse>();
            if (skill.IsApproved && request?.Aliases != null && request.Aliases.Count > 0)
            {
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { normalizedName };
                foreach (var rawAlias in request.Aliases)
                {
                    var aliasText = (rawAlias ?? string.Empty).Trim();
                    var normAlias = SkillTaxonomyNormalizer.NormalizeKey(aliasText);
                    if (normAlias.Length == 0 || normAlias.Length > 100) continue;
                    if (!seen.Add(normAlias)) continue;
                    if (existingAliasSet.Contains(normAlias)) continue;
                    if (existingSkills.Any(item => SkillTaxonomyNormalizer.NormalizeKey(item.Name) == normAlias)) continue;

                    var aliasEntity = new SkillAlias
                    {
                        SkillID = skill.Id,
                        Alias = aliasText,
                        NormalizedAlias = normAlias
                    };
                    _context.SkillAliases.Add(aliasEntity);
                    existingAliasSet.Add(normAlias);
                }

                await _context.SaveChangesAsync();

                createdAliases = await _context.SkillAliases
                    .AsNoTracking()
                    .Where(a => a.SkillID == skill.Id)
                    .OrderBy(a => a.Alias)
                    .Select(a => new SkillAliasResponse { Id = a.SkillAliasID, Alias = a.Alias })
                    .ToListAsync();
            }

            return CreatedAtAction(nameof(GetSkills), new SkillTaxonomyResponse
            {
                Id = skill.Id,
                Name = skill.Name,
                IsApproved = skill.IsApproved,
                Aliases = createdAliases
            });
        }

        [HttpPut("{skillId:int}/approve")]
        public async Task<IActionResult> UpdateSkillApproval(int skillId, [FromBody] ApproveSkillRequest request)
        {
            var skill = await _context.Skills.FirstOrDefaultAsync(item => item.Id == skillId);
            if (skill == null)
            {
                return NotFound(new { message = "Không tìm thấy kỹ năng." });
            }

            var nextApproved = request?.IsApproved ?? true;
            if (nextApproved && !skill.IsApproved)
            {
                var normalizedName = SkillTaxonomyNormalizer.NormalizeKey(skill.Name);
                var conflict = await _context.Skills
                    .AsNoTracking()
                    .Where(item => item.Id != skillId && item.IsApproved)
                    .Select(item => item.Name)
                    .ToListAsync();
                if (conflict.Any(name => SkillTaxonomyNormalizer.NormalizeKey(name) == normalizedName))
                {
                    return BadRequest(new { message = $"Kỹ năng \"{skill.Name}\" trùng tên chuẩn với kỹ năng đã duyệt khác." });
                }
            }

            skill.IsApproved = nextApproved;
            await _context.SaveChangesAsync();

            return Ok(new
            {
                id = skill.Id,
                name = skill.Name,
                isApproved = skill.IsApproved,
                message = skill.IsApproved ? "Đã duyệt kỹ năng vào từ điển chuẩn." : "Đã chuyển kỹ năng về trạng thái chờ duyệt."
            });
        }

        [HttpDelete("{skillId:int}")]
        public async Task<IActionResult> DeleteSkill(int skillId)
        {
            var skill = await _context.Skills
                .Include(item => item.Aliases)
                .FirstOrDefaultAsync(item => item.Id == skillId);
            if (skill == null)
            {
                return NotFound(new { message = "Không tìm thấy kỹ năng cần xóa." });
            }

            if (skill.Aliases != null && skill.Aliases.Count > 0)
            {
                _context.SkillAliases.RemoveRange(skill.Aliases);
            }
            _context.Skills.Remove(skill);
            await _context.SaveChangesAsync();

            return NoContent();
        }

        [HttpGet("discovery-queue")]
        public async Task<IActionResult> GetDiscoveryQueue(CancellationToken cancellationToken)
        {
            var queue = await _skillDiscoveryService.ReadQueueAsync(cancellationToken);
            return Ok(queue);
        }

        [HttpPost("discovery-queue/collect")]
        public async Task<IActionResult> CollectDiscoveryQueue(CancellationToken cancellationToken)
        {
            var pendingCount = await _skillDiscoveryService.CollectAsync(cancellationToken);
            var queue = await _skillDiscoveryService.ReadQueueAsync(cancellationToken);
            return Ok(new
            {
                message = $"Đã quét xong CV và ghi nhận {pendingCount} kỹ năng đề xuất.",
                pendingCount,
                queue
            });
        }

        [HttpPost("{skillId:int}/aliases")]
        public async Task<IActionResult> CreateAlias(int skillId, [FromBody] CreateSkillAliasRequest request)
        {
            var aliasText = request?.Alias?.Trim() ?? string.Empty;
            var normalizedAlias = SkillTaxonomyNormalizer.NormalizeKey(aliasText);
            if (normalizedAlias.Length == 0)
                return BadRequest("Bí danh kỹ năng không được để trống.");

            var skill = await _context.Skills.FirstOrDefaultAsync(item => item.Id == skillId);
            if (skill == null) return NotFound("Không tìm thấy kỹ năng cần thêm bí danh.");
            if (!skill.IsApproved) return BadRequest("Chỉ được thêm bí danh cho kỹ năng đã duyệt.");

            var approvedNames = await _context.Skills
                .Where(item => item.IsApproved)
                .Select(item => new { item.Id, item.Name })
                .ToListAsync();
            var conflictingSkill = approvedNames.FirstOrDefault(item =>
                SkillTaxonomyNormalizer.NormalizeKey(item.Name) == normalizedAlias);
            if (conflictingSkill != null)
            {
                return BadRequest(conflictingSkill.Id == skillId
                    ? "Bí danh trùng với tên chuẩn của kỹ năng này."
                    : $"Bí danh đang là tên chuẩn của kỹ năng {conflictingSkill.Name}.");
            }

            var existingAliases = await _context.SkillAliases.AsNoTracking().ToListAsync();
            var conflictingAlias = existingAliases.FirstOrDefault(item =>
                string.Equals(item.NormalizedAlias, normalizedAlias, StringComparison.OrdinalIgnoreCase));
            if (conflictingAlias != null)
                return BadRequest("Bí danh này đã được gán cho một kỹ năng khác.");

            var alias = new SkillAlias
            {
                SkillID = skillId,
                Alias = aliasText,
                NormalizedAlias = normalizedAlias
            };
            _context.SkillAliases.Add(alias);
            await _context.SaveChangesAsync();

            return CreatedAtAction(nameof(GetSkills), new SkillAliasResponse
            {
                Id = alias.SkillAliasID,
                Alias = alias.Alias
            });
        }

        [HttpDelete("{skillId:int}/aliases/{aliasId:int}")]
        public async Task<IActionResult> DeleteAlias(int skillId, int aliasId)
        {
            var alias = await _context.SkillAliases
                .FirstOrDefaultAsync(item => item.SkillAliasID == aliasId && item.SkillID == skillId);
            if (alias == null) return NotFound("Không tìm thấy bí danh kỹ năng.");

            _context.SkillAliases.Remove(alias);
            await _context.SaveChangesAsync();
            return NoContent();
        }

        [HttpPost("sync")]
        public async Task<IActionResult> SyncSkills([FromBody] List<string> newSkills)
        {
            if (newSkills == null || !newSkills.Any())
            {
                return BadRequest("Danh sách kỹ năng rỗng.");
            }

            var existingSkills = await _context.Skills
                .Select(s => s.Name.ToLower().Trim())
                .ToListAsync();

            var addedCount = 0;
            foreach (var skillName in newSkills)
            {
                var cleanedName = skillName.Trim();
                if (string.IsNullOrEmpty(cleanedName) || cleanedName.Length > 100) continue;

                if (!existingSkills.Contains(cleanedName.ToLower()))
                {
                    _context.Skills.Add(new Skill
                    {
                        Name = cleanedName,
                        IsApproved = false
                    });
                    existingSkills.Add(cleanedName.ToLower());
                    addedCount++;
                }
            }

            if (addedCount > 0)
            {
                await _context.SaveChangesAsync();
            }

            return Ok(new
            {
                status = "success",
                message = $"Đã đưa {addedCount} kỹ năng mới vào hàng chờ duyệt; chưa dùng để chấm điểm hoặc khai phá.",
                added_count = addedCount
            });
        }
    }
}
