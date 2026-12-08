using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using RecruitmentBackend.Data;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace RecruitmentBackend.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class MetadataController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly IMemoryCache _cache;
        private static readonly TimeSpan MetaCacheTtl = TimeSpan.FromSeconds(60);

        public MetadataController(AppDbContext context, IMemoryCache cache)
        {
            _context = context;
            _cache = cache;
        }

        // Lấy danh sách Lĩnh vực & Chuyên ngành con (đã làm phẳng, cache 60s)
        [HttpGet("categories")]
        public async Task<IActionResult> GetCategories()
        {
            var categories = await _cache.GetOrCreateAsync("meta:public:categories", async entry =>
            {
                entry.AbsoluteExpirationRelativeToNow = MetaCacheTtl;
                return await _context.Categories
                    .AsNoTracking()
                    .Where(c => c.IsActive)
                    .OrderBy(c => c.Name)
                    .Select(c => new {
                        id = c.CategoryID,
                        name = c.Name,
                        parentId = c.ParentId
                    })
                    .ToListAsync();
            });

            return Ok(categories);
        }

        // Lấy danh sách cấp bậc (cache 60s)
        [HttpGet("job-levels")]
        public async Task<IActionResult> GetJobLevels()
        {
            var levels = await _cache.GetOrCreateAsync("meta:public:job-levels", async entry =>
            {
                entry.AbsoluteExpirationRelativeToNow = MetaCacheTtl;
                return await _context.JobLevels
                    .AsNoTracking()
                    .Where(l => l.IsActive)
                    .OrderBy(l => l.Name)
                    .Select(l => new {
                        id = l.JobLevelID,
                        name = l.Name,
                        parentId = l.ParentId
                    })
                    .ToListAsync();
            });

            return Ok(levels);
        }

        // Lấy danh sách Chi nhánh / Địa điểm (cache 60s)
        [HttpGet("branches")]
        public async Task<IActionResult> GetBranches()
        {
            var branches = await _cache.GetOrCreateAsync("meta:public:branches", async entry =>
            {
                entry.AbsoluteExpirationRelativeToNow = MetaCacheTtl;
                return await _context.Branches
                    .AsNoTracking()
                    .Where(b => b.IsActive)
                    .OrderBy(b => b.BranchName)
                    .Select(b => new {
                        id = b.BranchID,
                        name = b.BranchName
                    })
                    .ToListAsync();
            });

            return Ok(branches);
        }

        [HttpGet("criterion-groups")]
        public async Task<IActionResult> GetCriterionGroups()
        {
            var groups = await _cache.GetOrCreateAsync("meta:public:criterion-groups", async entry =>
            {
                entry.AbsoluteExpirationRelativeToNow = MetaCacheTtl;
                return await _context.CriterionGroups
                    .AsNoTracking()
                    .Where(group => group.IsActive)
                    .OrderBy(group => group.DisplayOrder)
                    .ThenBy(group => group.Name)
                    .Select(group => new
                    {
                        id = group.CriterionGroupID,
                        name = group.Name,
                        evaluationMode = group.EvaluationMode,
                        description = group.Description
                    })
                    .ToListAsync();
            });

            return Ok(groups);
        }
    }
}
