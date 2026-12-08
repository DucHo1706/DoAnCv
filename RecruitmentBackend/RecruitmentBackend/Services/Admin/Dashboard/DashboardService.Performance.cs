using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using RecruitmentBackend.Data;
using RecruitmentBackend.Interfaces;
using RecruitmentBackend.Models;
using RecruitmentBackend.Constants;
using System.Text.Json;


namespace RecruitmentBackend.Services
{
    public partial class DashboardService
    {
        public async Task<object> GetRecruiterPerformanceStatsAsync()
        {
            const string cacheKey = "dash:admin:recruiter-performance";
            if (_cache.TryGetValue(cacheKey, out object? cachedPerf) && cachedPerf != null)
            {
                return cachedPerf;
            }

            try
            {
                var recruiters = await _context.Recruiters
                    .AsNoTracking()
                    .Include(r => r.Account)
                    .Include(r => r.RecruiterBranches)
                    .ToListAsync();

                var cachedBranches = await GetCachedBranchesAsync();
                var allBranches = cachedBranches.ToDictionary(b => b.id, b => b.name);

                var recruiterIds = recruiters.Select(r => r.RecruiterID).ToList();

                var jobs = recruiterIds.Count == 0
                    ? new List<(string JobID, string RecruiterID, string Status, DateTime CreatedAt)>()
                        .Select(j => new { j.JobID, j.RecruiterID, j.Status, j.CreatedAt }).ToList()
                    : await _context.JobPostings
                        .AsNoTracking()
                        .Where(j => recruiterIds.Contains(j.RecruiterID))
                        .Select(j => new
                        {
                            j.JobID,
                            j.RecruiterID,
                            j.Status,
                            j.CreatedAt
                        })
                        .ToListAsync();

                var jobIds = jobs.Select(j => j.JobID).ToList();

                var apps = jobIds.Count == 0
                    ? new List<(string ApplicationID, string JobID, string Status, decimal? FitScore, bool HasInterview)>()
                        .Select(a => new { a.ApplicationID, a.JobID, a.Status, a.FitScore, a.HasInterview }).ToList()
                    : await _context.Applications
                        .AsNoTracking()
                        .Where(a => jobIds.Contains(a.JobID))
                        .Select(a => new
                        {
                            a.ApplicationID,
                            a.JobID,
                            a.Status,
                            FitScore = a.AIEvaluation != null ? (decimal?)a.AIEvaluation.FitScore : null,
                            HasInterview = a.InterviewSchedule != null
                        })
                        .ToListAsync();

                var jobMap = jobs.ToLookup(j => j.RecruiterID);

                var list = recruiters.Select(r =>
                {
                    var rJobs = jobMap[r.RecruiterID].ToList();
                    var rJobIds = new HashSet<string>(rJobs.Select(j => j.JobID));
                    var rApps = apps.Where(a => rJobIds.Contains(a.JobID)).ToList();

                    int totalJobs = rJobs.Count;
                    int publishedJobs = rJobs.Count(j => j.Status == "Published");
                    int pendingJobs = rJobs.Count(j => j.Status == "Pending");
                    int rejectedJobs = rJobs.Count(j => j.Status == "Rejected");
                    int closedJobs = rJobs.Count(j => j.Status == "Closed" || j.Status == "Locked");
                    int totalApplications = rApps.Count;
                    int totalInterviews = rApps.Count(a => a.HasInterview);
                    int hiredCount = rApps.Count(a => a.Status == "Hired" || a.Status == "Passed" || a.Status == "Approved");

                    var scores = rApps.Where(a => a.FitScore.HasValue).Select(a => (double)a.FitScore!.Value).ToList();
                    double avgMatchScore = scores.Count > 0 ? Math.Round(scores.Average(), 1) : 0;

                    var branchNames = r.RecruiterBranches != null
                        ? r.RecruiterBranches.Select(rb => allBranches.TryGetValue(rb.BranchID, out var bName) ? bName : null).Where(b => !string.IsNullOrEmpty(b)).ToList()
                        : new List<string?>();

                    return new
                    {
                        recruiterId = r.RecruiterID,
                        accountId = r.AccountID,
                        fullName = string.IsNullOrWhiteSpace(r.FullName) ? (r.Account?.Email ?? "HR Mặc định") : r.FullName,
                        email = r.Account?.Email ?? "N/A",
                        phone = string.IsNullOrWhiteSpace(r.Phone) ? "Chưa cập nhật" : r.Phone,
                        branches = branchNames.Count > 0 ? string.Join(", ", branchNames) : "Toàn hệ thống",
                        totalJobs,
                        publishedJobs,
                        pendingJobs,
                        rejectedJobs,
                        closedJobs,
                        totalApplications,
                        totalInterviews,
                        hiredCount,
                        avgMatchScore
                    };
                }).OrderByDescending(r => r.totalJobs).ThenByDescending(r => r.totalApplications).ToList();

                var perfResponse = new
                {
                    isSuccess = true,
                    data = list
                };
                _cache.Set(cacheKey, perfResponse, DashboardCacheTtl);
                return perfResponse;
            }
            catch (Exception ex)
            {
                return new
                {
                    isSuccess = false,
                    message = "Lỗi khi lấy thông tin hiệu suất Recruiter: " + ex.Message,
                    data = new List<object>()
                };
            }
        }

        private static string MapApplicationStage(string? status)
        {
            if (string.IsNullOrWhiteSpace(status)) return "applied";

            string s = status.Trim().ToLowerInvariant();

            if (s.Contains("interview") || s.Contains("phỏng vấn") || s.Contains("schedule"))
                return "interview";

            if (s.Contains("offer") || s.Contains("hire") || s.Contains("nhận việc") || s.Contains("trúng tuyển") || s.Contains("accept") || s.Contains("pass"))
                return "offer";

            if (s.Contains("reject") || s.Contains("từ chối") || s.Contains("fail") || s.Contains("decline"))
                return "rejected";

            if (s.Contains("review") || s.Contains("xem xét") || s.Contains("duyệt") || s.Contains("shortlist") || s.Contains("evaluated") || s.Contains("read"))
                return "reviewing";

            return "applied";
        }
    }
}
