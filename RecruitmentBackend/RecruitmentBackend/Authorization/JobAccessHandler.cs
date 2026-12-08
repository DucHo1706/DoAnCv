using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using RecruitmentBackend.Data;
using RecruitmentBackend.Models;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;

namespace RecruitmentBackend.Authorization
{
    public class JobAccessRequirement : IAuthorizationRequirement { }

    public class JobAccessHandler : AuthorizationHandler<JobAccessRequirement, JobPosting>
    {
        private readonly AppDbContext _context;

        public JobAccessHandler(AppDbContext context)
        {
            _context = context;
        }

        protected override async Task HandleRequirementAsync(
            AuthorizationHandlerContext context,
            JobAccessRequirement requirement,
            JobPosting job)
        {
            if (job == null)
            {
                return;
            }

            string? accountId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrWhiteSpace(accountId))
            {
                return;
            }

            if (context.User.IsInRole("Admin"))
            {
                context.Succeed(requirement);
                return;
            }

            string? callerRecruiterId = await _context.Recruiters
                .AsNoTracking()
                .Where(r => r.AccountID == accountId)
                .Select(r => r.RecruiterID)
                .FirstOrDefaultAsync();

            if (string.IsNullOrWhiteSpace(callerRecruiterId))
            {
                return;
            }

            if (job.RecruiterID == callerRecruiterId)
            {
                context.Succeed(requirement);
                return;
            }

            if (!string.IsNullOrWhiteSpace(job.BranchID))
            {
                bool sameBranch = await _context.RecruiterBranches
                    .AsNoTracking()
                    .AnyAsync(rb => rb.RecruiterID == callerRecruiterId && rb.BranchID == job.BranchID);

                if (sameBranch)
                {
                    context.Succeed(requirement);
                }
            }
        }
    }
}
