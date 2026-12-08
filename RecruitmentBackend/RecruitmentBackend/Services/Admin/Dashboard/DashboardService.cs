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
        private readonly AppDbContext _context;
        private readonly IMemoryCache _cache;

        private static readonly TimeSpan DashboardCacheTtl = TimeSpan.FromSeconds(25);
        private static readonly TimeSpan MetadataCacheTtl = TimeSpan.FromSeconds(60);

        public DashboardService(AppDbContext context, IMemoryCache cache)
        {
            _context = context;
            _cache = cache;
        }

        private Task<List<CachedCategoryOption>> GetCachedCategoriesAsync() =>
            _cache.GetOrCreateAsync("dash:meta:categories", async entry =>
            {
                entry.AbsoluteExpirationRelativeToNow = MetadataCacheTtl;
                return await _context.Categories
                    .AsNoTracking()
                    .Where(c => c.IsActive)
                    .OrderBy(c => c.Name)
                    .Select(c => new CachedCategoryOption(c.CategoryID, c.Name, c.ParentId))
                    .ToListAsync();
            })!;

        private Task<List<CachedPositionOption>> GetCachedPositionsAsync() =>
            _cache.GetOrCreateAsync("dash:meta:positions", async entry =>
            {
                entry.AbsoluteExpirationRelativeToNow = MetadataCacheTtl;
                return await _context.Positions
                    .AsNoTracking()
                    .OrderBy(p => p.PositionName)
                    .Select(p => new CachedPositionOption(p.PositionID, p.PositionName, p.CategoryID))
                    .ToListAsync();
            })!;

        private Task<List<CachedJobLevelOption>> GetCachedJobLevelsAsync() =>
            _cache.GetOrCreateAsync("dash:meta:joblevels", async entry =>
            {
                entry.AbsoluteExpirationRelativeToNow = MetadataCacheTtl;
                return await _context.JobLevels
                    .AsNoTracking()
                    .Where(l => l.IsActive)
                    .OrderBy(l => l.Name)
                    .Select(l => new CachedJobLevelOption(l.JobLevelID, l.Name, l.ParentId))
                    .ToListAsync();
            })!;

        private Task<List<CachedBranchOption>> GetCachedBranchesAsync() =>
            _cache.GetOrCreateAsync("dash:meta:branches", async entry =>
            {
                entry.AbsoluteExpirationRelativeToNow = MetadataCacheTtl;
                return await _context.Branches
                    .AsNoTracking()
                    .OrderBy(b => b.BranchName)
                    .Select(b => new CachedBranchOption(b.BranchID, b.BranchName))
                    .ToListAsync();
            })!;

        private sealed record CachedCategoryOption(string categoryId, string categoryName, string? parentId);
        private sealed record CachedPositionOption(string id, string name, string? categoryId);
        private sealed record CachedJobLevelOption(string id, string name, string? parentId);
        private sealed record CachedBranchOption(string id, string name);

        public async Task<object> GetAdminDashboardStatsAsync(string? categoryId, string? positionId, string? jobLevelId, string? branchId, string? jobId, DateTime? fromDate, DateTime? toDate)
        {
            string cacheKey = $"dash:admin:{categoryId}|{positionId}|{jobLevelId}|{branchId}|{jobId}|{fromDate:yyyyMMdd}|{toDate:yyyyMMdd}";
            if (_cache.TryGetValue(cacheKey, out object? cachedResult) && cachedResult != null)
            {
                return cachedResult;
            }
            string? selectedCategoryId = NormalizeCategoryId(categoryId);
            string? selectedPositionId = NormalizeFilterId(positionId);
            string? selectedJobLevelId = NormalizeFilterId(jobLevelId);
            string? selectedBranchId = NormalizeFilterId(branchId);
            string? selectedJobId = NormalizeFilterId(jobId);

            DateTime? fromDateValue = null;
            DateTime? toDateExclusive = null;

            if (fromDate.HasValue == true)
            {
                fromDateValue = fromDate.Value.Date;
            }

            if (toDate.HasValue == true)
            {
                toDateExclusive = toDate.Value.Date.AddDays(1);
            }

            DateTime snapshotDateExclusive;

            if (toDateExclusive.HasValue == true)
            {
                snapshotDateExclusive = toDateExclusive.Value;
            }
            else
            {
                snapshotDateExclusive = DateTime.Now;
            }

            DateTime snapshotDate;

            if (toDateExclusive.HasValue == true)
            {
                snapshotDate = toDateExclusive.Value.Date.AddDays(-1);
            }
            else
            {
                snapshotDate = DateTime.Now;
            }

            var categoryRows = await GetCachedCategoriesAsync();
            var categoryOptions = categoryRows;
            HashSet<string>? selectedCategoryScope = null;
            if (!string.IsNullOrWhiteSpace(selectedCategoryId))
            {
                selectedCategoryScope = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { selectedCategoryId };
                bool changed;
                do
                {
                    changed = false;
                    foreach (var category in categoryRows.Where(item =>
                                 !string.IsNullOrWhiteSpace(item.parentId)
                                 && selectedCategoryScope.Contains(item.parentId!)))
                    {
                        changed |= selectedCategoryScope.Add(category.categoryId);
                    }
                } while (changed);
            }

            /*
                QUICK METRIC 1:
                Tổng Người Dùng theo dạng snapshot.

                Ví dụ:
                - Không chọn thời gian: lấy tổng user hiện tại.
                - Chọn tuần trước: lấy tổng user đã tồn tại tính đến cuối tuần trước.
            */
            var accountList = await _context.Accounts
                .AsNoTracking()
                .Where(account => account.CreatedAt < snapshotDateExclusive)
                .Select(account => account.RoleEntity != null ? account.RoleEntity.Name : "")
                .ToListAsync();

            int totalUsers = accountList.Count;

            int totalHrUsers = accountList.Count(role =>
                role == "Recruiter" || role == "HR");

            int totalCandidateUsers = accountList.Count(role => role == "Candidate");

            /*
                Lấy toàn bộ Job kèm lĩnh vực.
                Không filter ngày ở query chính, vì ta cần dùng lại cho:
                - Snapshot active job.
                - Job mới trong khoảng thời gian.
                - Tỷ trọng lĩnh vực.
            */
            var allJobs = await (from job in _context.JobPostings.AsNoTracking()
                                 join position in _context.Positions.AsNoTracking() on job.PositionID equals position.PositionID into positionGroup
                                 from position in positionGroup.DefaultIfEmpty()
                                 join jobCategory in _context.Categories.AsNoTracking() on job.CategoryID equals jobCategory.CategoryID into jobCategoryGroup
                                 from jobCategory in jobCategoryGroup.DefaultIfEmpty()
                                 join positionCategory in _context.Categories.AsNoTracking() on position.CategoryID equals positionCategory.CategoryID into positionCategoryGroup
                                 from positionCategory in positionCategoryGroup.DefaultIfEmpty()
                                 select new AdminDashboardJobItem
                                 {
                                     JobId = job.JobID,
                                     PositionId = job.PositionID,
                                     PositionName = position != null ? position.PositionName : "Chưa cập nhật vị trí",
                                     JobLevelId = job.JobLevelID,
                                     BranchId = job.BranchID,
                                     Status = job.Status,
                                     StartDate = job.StartDate,
                                     Deadline = job.Deadline,
                                     CreatedAt = job.CreatedAt,
                                     CategoryId = string.IsNullOrWhiteSpace(job.CategoryID) == false
                                         ? job.CategoryID
                                         : position != null
                                             ? position.CategoryID
                                             : null,
                                     CategoryName = jobCategory != null
                                         ? jobCategory.Name
                                         : positionCategory != null
                                             ? positionCategory.Name
                                             : "Chưa phân loại"
                                 }).ToListAsync();

            /*
                Jobs trong khoảng filter:
                Dùng cho biểu đồ tăng trưởng nền tảng:
                - Tin đăng mới theo ngày.
            */
            var jobsInSelectedRange = allJobs
                .Where(job => IsDashboardJobMatched(job, selectedCategoryScope, selectedPositionId, selectedJobLevelId, selectedBranchId, selectedJobId))
                .Where(job => IsDateInRange(job.CreatedAt, fromDateValue, toDateExclusive) == true)
                .ToList();

            /*
                Jobs snapshot:
                Dùng cho:
                - Card Tin Tuyển Dụng Active.
                - Donut tỷ trọng tin đăng theo lĩnh vực.

                Ý nghĩa:
                Tính các job đã tồn tại tính đến ngày kết thúc filter.
            */
            var snapshotJobs = allJobs
                .Where(job => IsDashboardJobMatched(job, selectedCategoryScope, selectedPositionId, selectedJobLevelId, selectedBranchId, selectedJobId))
                .Where(job => job.CreatedAt < snapshotDateExclusive)
                .ToList();

            /*
                QUICK METRIC 2:
                Tin Tuyển Dụng Active tại mốc snapshot.

                Ví dụ:
                - Chọn tuần trước: job nào đã được tạo trước/cuối tuần trước,
                  status Published, deadline vẫn còn hiệu lực tại cuối tuần trước.
            */
            int totalJobs = snapshotJobs.Count;
            int activeJobs = snapshotJobs.Count(job =>
                job.Status == "Published" &&
                (!job.StartDate.HasValue || job.StartDate.Value.Date <= snapshotDate.Date) &&
                job.Deadline.Date >= snapshotDate.Date);
            int pendingJobs = snapshotJobs.Count(job => job.Status == "Pending");
            int closedJobs = snapshotJobs.Count(job =>
                job.Status == "Closed" ||
                job.Status == "Archived" ||
                (job.Status == "Published" && job.Deadline.Date < snapshotDate.Date));
            int rejectedJobs = snapshotJobs.Count(job => job.Status == "Rejected");

            /*
                Lấy toàn bộ Application kèm CV, Job, Category, AI Evaluation.
                Không filter ngày ở query chính để còn dùng cho snapshot và range.
            */
            var allApplications = allJobs.Count == 0
                ? new List<AdminDashboardApplicationItem>()
                : await (from application in _context.Applications.AsNoTracking()
                                         join cv in _context.CandidateCVs.AsNoTracking() on application.CVID equals cv.CVID
                                         join job in _context.JobPostings.AsNoTracking() on application.JobID equals job.JobID
                                         join position in _context.Positions.AsNoTracking() on job.PositionID equals position.PositionID into positionGroup
                                         from position in positionGroup.DefaultIfEmpty()
                                         join jobCategory in _context.Categories.AsNoTracking() on job.CategoryID equals jobCategory.CategoryID into jobCategoryGroup
                                         from jobCategory in jobCategoryGroup.DefaultIfEmpty()
                                         join positionCategory in _context.Categories.AsNoTracking() on position.CategoryID equals positionCategory.CategoryID into positionCategoryGroup
                                         from positionCategory in positionCategoryGroup.DefaultIfEmpty()
                                         join ai in _context.AIEvaluations.AsNoTracking() on application.ApplicationID equals ai.ApplicationID into aiGroup
                                         from ai in aiGroup.DefaultIfEmpty()
                                         select new AdminDashboardApplicationItem
                                         {
                                             ApplicationId = application.ApplicationID,
                                             JobId = job.JobID,
                                             PositionId = job.PositionID,
                                             JobLevelId = job.JobLevelID,
                                             BranchId = job.BranchID,
                                             ApplicationStatus = application.Status,
                                             AppliedAt = application.AppliedAt,
                                             CvId = cv.CVID,
                                             CvFilePath = cv.FilePath,
                                             HasRawText = !string.IsNullOrEmpty(cv.RawText),
                                             HasExtractedSkills = !string.IsNullOrEmpty(cv.CVExtractedSkills),
                                             AiEvaluationId = ai != null ? ai.EvaluationID : null,
                                             AiFitScore = ai != null ? ai.FitScore : null,
                                             AiEvaluatedAt = ai != null ? ai.EvaluatedAt : null,
                                             CategoryId = string.IsNullOrWhiteSpace(job.CategoryID) == false
                                                 ? job.CategoryID
                                                 : position != null
                                                     ? position.CategoryID
                                                     : null,
                                             CategoryName = jobCategory != null
                                                 ? jobCategory.Name
                                                 : positionCategory != null
                                                     ? positionCategory.Name
                                                     : "Chưa phân loại"
                                         }).ToListAsync();

            /*
                Applications trong khoảng filter:
                Dùng cho:
                - Activity trend: CV nộp theo ngày.
                - Conversion funnel.
                - OCR/NLP error rate.
            */
            var filteredApplications = allApplications
                .Where(item => IsDashboardApplicationMatched(item, selectedCategoryScope, selectedPositionId, selectedJobLevelId, selectedBranchId, selectedJobId))
                .Where(item => IsDateInRange(item.AppliedAt, fromDateValue, toDateExclusive) == true)
                .ToList();

            /*
                Applications snapshot:
                Dùng cho card CV đã phân tích AI.
                Ý nghĩa: hồ sơ đã nộp tính đến ngày kết thúc filter.
            */
            var snapshotApplications = allApplications
                .Where(item => IsDashboardApplicationMatched(item, selectedCategoryScope, selectedPositionId, selectedJobLevelId, selectedBranchId, selectedJobId))
                .Where(item => item.AppliedAt < snapshotDateExclusive)
                .ToList();

            /*
                QUICK METRIC 3:
                CV đã phân tích AI tính đến mốc snapshot.

                Điều kiện:
                - Application đã tồn tại trước mốc snapshot.
                - Có AIEvaluation.
                - AIEvaluation cũng đã hoàn tất trước mốc snapshot.
            */
            var analyzedApplications = snapshotApplications
                .Where(item =>
                    item.AiEvaluatedAt.HasValue &&
                    item.AiEvaluatedAt.Value < snapshotDateExclusive)
                .ToList();

            int analyzedCvs = analyzedApplications.Count;

            /*
                QUICK METRIC 4:
                Trạng thái máy chủ AI.

                Nếu Admin có chọn khoảng thời gian:
                - Tính Avg xử lý AI của các CV được AI đánh giá trong khoảng đó.

                Nếu không chọn khoảng thời gian:
                - Tính Avg xử lý AI của toàn bộ CV đã phân tích tính đến hiện tại.
            */
            var performanceApplications = allApplications
                .Where(item => IsDashboardApplicationMatched(item, selectedCategoryScope, selectedPositionId, selectedJobLevelId, selectedBranchId, selectedJobId))
                .Where(item =>
                    item.AiEvaluatedAt.HasValue &&
                    IsDateInRange(item.AiEvaluatedAt.Value, fromDateValue, toDateExclusive) == true)
                .ToList();

            if (fromDateValue.HasValue == false && toDateExclusive.HasValue == false)
            {
                performanceApplications = analyzedApplications;
            }

            decimal? averageProcessingSeconds = BuildAverageProcessingSeconds(performanceApplications);
            string aiServerStatus = BuildAiServerStatus(averageProcessingSeconds);

            // TÍNH TOÁN CÁC CHỈ SỐ BỔ SUNG CHO DOANH NGHIỆP
            int highMatchCount = analyzedApplications.Count(item => item.AiFitScore >= 75);
            double highMatchRate = analyzedCvs > 0 ? Math.Round((double)highMatchCount / analyzedCvs * 100, 1) : 0;

            var filteredApplicationIds = filteredApplications.Select(item => item.ApplicationId).ToList();
            var hiredEvents = await _context.ApplicationStatusHistories.AsNoTracking()
                .Where(history => filteredApplicationIds.Contains(history.ApplicationID)
                    && history.ToStatus == ApplicationStatuses.Hired)
                .Select(history => new { history.ApplicationID, history.ChangedAtUtc })
                .ToListAsync();
            var appliedAtById = filteredApplications.ToDictionary(item => item.ApplicationId, item => item.AppliedAt);
            var hireDurations = hiredEvents
                .Where(item => appliedAtById.ContainsKey(item.ApplicationID))
                .Select(item => Math.Max(0, (VietnamTimeService.ToLocal(item.ChangedAtUtc) - appliedAtById[item.ApplicationID]).TotalDays))
                .ToList();
            double timeToHireDays = hireDurations.Count > 0 ? Math.Round(hireDurations.Average(), 1) : 0;

            var branchNames = await _context.Branches.AsNoTracking()
                .ToDictionaryAsync(branch => branch.BranchID, branch => branch.BranchName);
            var topBranches = snapshotJobs
                .Where(job => job.Status == "Published"
                    && (!job.StartDate.HasValue || job.StartDate.Value.Date <= snapshotDate.Date)
                    && job.Deadline.Date >= snapshotDate.Date
                    && !string.IsNullOrWhiteSpace(job.BranchId))
                .GroupBy(job => job.BranchId!)
                .Select(group => new
                {
                    branchName = branchNames.TryGetValue(group.Key, out var name) ? name : "Chưa cập nhật",
                    count = group.Count()
                })
                .OrderByDescending(item => item.count)
                .Take(5)
                .ToList();

            var adminApplicationIds = filteredApplications.Select(item => item.ApplicationId).ToList();
            var (adminTodayStartUtc, adminTodayEndUtc) = VietnamTimeService.GetUtcDayRange();
            var adminTodayEvents = adminApplicationIds.Count == 0
                ? new List<ApplicationStatusHistory>()
                : await _context.ApplicationStatusHistories
                    .AsNoTracking()
                    .Where(history => adminApplicationIds.Contains(history.ApplicationID)
                        && history.ChangedAtUtc >= adminTodayStartUtc
                        && history.ChangedAtUtc < adminTodayEndUtc)
                    .ToListAsync();
            int applicationsToday = adminTodayEvents
                .Where(history => history.ToStatus == ApplicationStatuses.Applied)
                .Select(history => history.ApplicationID)
                .Distinct()
                .Count();
            int statusChangesToday = adminTodayEvents
                .Count(history => history.FromStatus != history.ToStatus && history.FromStatus != string.Empty);

            var quickMetrics = new
            {
                totalUsers,
                totalHrUsers,
                totalCandidateUsers,
                totalJobs,
                activeJobs,
                pendingJobs,
                closedJobs,
                rejectedJobs,
                analyzedCvs,
                aiServerStatus,
                averageProcessingSeconds,
                highMatchRate,
                timeToHireDays,
                topBranches,
                applicationsToday,
                statusChangesToday
            };

            /*
                CHART DATA:
                - activityTrend: dữ liệu phát sinh trong khoảng filter.
                - jobCategoryShare: snapshot job theo lĩnh vực tính đến mốc filter.
                - conversionFunnel: application trong khoảng filter.
                - ocrErrorRate: CV/application trong khoảng filter.
            */
            var activityTrend = BuildActivityTrend(
                filteredApplications,
                jobsInSelectedRange,
                fromDateValue,
                toDateExclusive);

            var jobCategoryShare = BuildJobCategoryShare(snapshotJobs);

            var conversionFunnel = BuildConversionFunnel(filteredApplications);

            var ocrErrorRate = BuildOcrErrorRate(filteredApplications);

            var adminResponse = new
            {
                isSuccess = true,
                message = "Lấy thống kê Admin Dashboard thành công.",
                filters = new
                {
                    selectedCategoryId,
                    selectedPositionId,
                    selectedJobLevelId,
                    selectedBranchId,
                    selectedJobId,
                    fromDate = fromDateValue,
                    toDate
                },
                categoryOptions,
                positionOptions = await GetCachedPositionsAsync(),
                jobLevelOptions = await GetCachedJobLevelsAsync(),
                branchOptions = await GetCachedBranchesAsync(),
                jobOptions = allJobs.Select(item => new { jobId = item.JobId, jobTitle = item.PositionName, positionId = item.PositionId, jobLevelId = item.JobLevelId, branchId = item.BranchId, categoryId = item.CategoryId, status = item.Status, deadline = item.Deadline }).Distinct().OrderBy(item => item.jobTitle).ToList(),
                quickMetrics,
                activityTrend,
                jobCategoryShare,
                conversionFunnel,
                ocrErrorRate,

                /*
                    Giữ thêm các field phẳng này để frontend cũ hoặc code đang test
                    không bị vỡ nếu còn gọi trực tiếp.
                */
                totalUsers,
                totalHrUsers,
                totalCandidateUsers,
                activeJobs,
                analyzedCvs,
                aiServerStatus,
                averageProcessingSeconds
            };

            _cache.Set(cacheKey, adminResponse, DashboardCacheTtl);
            return adminResponse;
        }

    }
}
