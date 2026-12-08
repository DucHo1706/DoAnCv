using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using RecruitmentBackend.Data;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;

namespace RecruitmentBackend.Authorization
{
    public class ApplicationAccessRequirement : IAuthorizationRequirement { }

    public class ApplicationAccessHandler : AuthorizationHandler<ApplicationAccessRequirement, string>
    {
        private readonly AppDbContext _context;

        public ApplicationAccessHandler(AppDbContext context)
        {
            _context = context;
        }

        protected override async Task HandleRequirementAsync(
            AuthorizationHandlerContext context,
            ApplicationAccessRequirement requirement,
            string applicationId)
        {
            if (string.IsNullOrWhiteSpace(applicationId))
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

            List<string> callerBranchIds = string.IsNullOrWhiteSpace(callerRecruiterId)
                ? new List<string>()
                : await _context.RecruiterBranches
                    .AsNoTracking()
                    .Where(rb => rb.RecruiterID == callerRecruiterId)
                    .Select(rb => rb.BranchID)
                    .ToListAsync();

            bool canAccess = await (
                from application in _context.Applications.AsNoTracking()
                join cv in _context.CandidateCVs.AsNoTracking() on application.CVID equals cv.CVID
                join candidate in _context.Candidates.AsNoTracking() on cv.CandidateID equals candidate.CandidateID
                join job in _context.JobPostings.AsNoTracking() on application.JobID equals job.JobID
                where application.ApplicationID == applicationId &&
                      (candidate.AccountID == accountId ||
                       (!string.IsNullOrWhiteSpace(callerRecruiterId) &&
                        (job.RecruiterID == callerRecruiterId ||
                         (job.BranchID != null && callerBranchIds.Contains(job.BranchID)))))
                select application.ApplicationID
            ).AnyAsync();

            if (canAccess)
            {
                context.Succeed(requirement);
            }
        }
    }
}
