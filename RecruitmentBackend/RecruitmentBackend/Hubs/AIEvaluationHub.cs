using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using RecruitmentBackend.Data;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;

namespace RecruitmentBackend.Hubs
{
    [Authorize]
    public class AIEvaluationHub : Hub
    {
        public const string AdminUpdatesGroup = "role:admin";
        public static string RecruiterGroup(string recruiterId) => $"recruiter:{recruiterId}";
        public static string BranchGroup(string branchId) => $"branch:{branchId}";

        private readonly AppDbContext _context;

        public AIEvaluationHub(AppDbContext context)
        {
            _context = context;
        }

        public async Task JoinApplicationGroup(string applicationId)
        {
            if (string.IsNullOrWhiteSpace(applicationId))
            {
                throw new HubException("Mã hồ sơ ứng tuyển không hợp lệ.");
            }

            string? accountId = Context.User?.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrWhiteSpace(accountId))
            {
                throw new HubException("Không có quyền theo dõi hồ sơ ứng tuyển này.");
            }

            bool isAdmin = Context.User?.IsInRole("Admin") == true;
            if (isAdmin)
            {
                bool exists = await _context.Applications
                    .AsNoTracking()
                    .AnyAsync(a => a.ApplicationID == applicationId);
                if (!exists)
                {
                    throw new HubException("Không tìm thấy hồ sơ ứng tuyển này.");
                }
                await Groups.AddToGroupAsync(Context.ConnectionId, applicationId);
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

            if (!canAccess)
            {
                throw new HubException("Không có quyền theo dõi hồ sơ ứng tuyển này.");
            }
            await Groups.AddToGroupAsync(Context.ConnectionId, applicationId);
        }

        public async Task JoinStaffUpdates()
        {
            string? accountId = Context.User?.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrWhiteSpace(accountId))
            {
                throw new HubException("Không xác định được tài khoản đang đăng nhập.");
            }

            if (Context.User?.IsInRole("Admin") == true)
            {
                await Groups.AddToGroupAsync(Context.ConnectionId, AdminUpdatesGroup);
                return;
            }

            if (Context.User?.IsInRole("Recruiter") == true)
            {
                string? recruiterId = await _context.Recruiters
                    .AsNoTracking()
                    .Where(r => r.AccountID == accountId)
                    .Select(r => r.RecruiterID)
                    .FirstOrDefaultAsync();

                if (!string.IsNullOrWhiteSpace(recruiterId))
                {
                    await Groups.AddToGroupAsync(Context.ConnectionId, RecruiterGroup(recruiterId));

                    var branchIds = await _context.RecruiterBranches
                        .AsNoTracking()
                        .Where(rb => rb.RecruiterID == recruiterId)
                        .Select(rb => rb.BranchID)
                        .ToListAsync();

                    foreach (var branchId in branchIds.Where(id => !string.IsNullOrWhiteSpace(id)))
                    {
                        await Groups.AddToGroupAsync(Context.ConnectionId, BranchGroup(branchId));
                    }
                }
                return;
            }

            throw new HubException("Không có quyền tham gia kênh cập nhật nhân sự.");
        }
    }
}
