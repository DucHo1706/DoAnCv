using Microsoft.EntityFrameworkCore;
using RecruitmentBackend.Data;
using RecruitmentBackend.Models;

namespace RecruitmentBackend.Services
{
    public static class RecruiterProfileHelper
    {
        public static async Task<Recruiter?> EnsureRecruiterAsync(AppDbContext context, string? accountId)
        {
            if (string.IsNullOrWhiteSpace(accountId))
            {
                return null;
            }

            var existing = await context.Recruiters
                .FirstOrDefaultAsync(r => r.AccountID == accountId);

            if (existing != null)
            {
                return existing;
            }

            var account = await context.Accounts
                .AsNoTracking()
                .Include(a => a.RoleEntity)
                .FirstOrDefaultAsync(a => a.AccountID == accountId);

            if (account == null)
            {
                return null;
            }

            var roleName = account.RoleEntity?.Name ?? string.Empty;
            bool isRecruiterAccount =
                string.Equals(roleName, "Recruiter", StringComparison.OrdinalIgnoreCase)
                || string.Equals(roleName, "HR", StringComparison.OrdinalIgnoreCase)
                || account.RoleID == "2";

            if (!isRecruiterAccount)
            {
                return null;
            }

            var candidateFallback = await context.Candidates
                .AsNoTracking()
                .Where(c => c.AccountID == accountId)
                .Select(c => new { c.FullName, c.Phone })
                .FirstOrDefaultAsync();

            string fallbackName = !string.IsNullOrWhiteSpace(candidateFallback?.FullName)
                ? candidateFallback.FullName
                : (!string.IsNullOrWhiteSpace(account.Email) && account.Email.Contains('@')
                    ? account.Email.Split('@')[0]
                    : "Nhà tuyển dụng");

            var recruiter = new Recruiter
            {
                RecruiterID = Guid.NewGuid().ToString(),
                AccountID = accountId,
                FullName = fallbackName,
                Phone = candidateFallback?.Phone ?? string.Empty,
                Department = "Tuyển dụng & Nhân sự",
                CompanyBranch = "Trụ sở chính"
            };

            context.Recruiters.Add(recruiter);
            await context.SaveChangesAsync();
            return recruiter;
        }

        public static async Task<string?> EnsureRecruiterIdAsync(AppDbContext context, string? accountId)
        {
            var recruiter = await EnsureRecruiterAsync(context, accountId);
            return recruiter?.RecruiterID;
        }
    }
}
