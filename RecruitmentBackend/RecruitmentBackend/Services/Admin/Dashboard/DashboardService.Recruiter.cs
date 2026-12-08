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
        public async Task<object> GetHrDashboardStatsAsync(string accountId, string? categoryId, string? positionId, string? jobLevelId, string? branchId, string? jobId, string? timeRange)
        {
            if (string.IsNullOrWhiteSpace(accountId) == true)
            {
                return new
                {
                    isSuccess = false,
                    message = "Không xác định được tài khoản HR đang đăng nhập."
                };
            }

            string cacheKey = $"dash:hr:{accountId}:{categoryId}|{positionId}|{jobLevelId}|{branchId}|{jobId}|{timeRange}";
            if (_cache.TryGetValue(cacheKey, out object? cachedHrResult) && cachedHrResult != null)
            {
                return cachedHrResult;
            }

            var recruiter = await RecruiterProfileHelper.EnsureRecruiterAsync(_context, accountId);

            if (recruiter == null)
            {
                return new
                {
                    isSuccess = false,
                    message = "Không tìm thấy thông tin nhà tuyển dụng hợp lệ."
                };
            }

            var branchIds = await _context.RecruiterBranches
                .AsNoTracking()
                .Where(rb => rb.RecruiterID == recruiter.RecruiterID)
                .Select(rb => rb.BranchID)
                .ToListAsync();

            var rawHrJobIds = await _context.JobPostings
                .AsNoTracking()
                .Where(job => job.RecruiterID == recruiter.RecruiterID
                    || string.IsNullOrEmpty(job.RecruiterID)
                    || (job.BranchID != null && branchIds.Contains(job.BranchID)))
                .Select(job => job.JobID)
                .ToListAsync();

            var unreadCounts = rawHrJobIds.Count == 0
                ? new Dictionary<string, int>()
                : await _context.Applications
                    .AsNoTracking()
                    .Where(a => rawHrJobIds.Contains(a.JobID) && a.Status == "Applied")
                    .GroupBy(a => a.JobID)
                    .Select(g => new { JobID = g.Key, Count = g.Count() })
                    .ToDictionaryAsync(g => g.JobID, g => g.Count);

            var allHrJobs = await (from job in _context.JobPostings.AsNoTracking()
                                where job.RecruiterID == recruiter.RecruiterID
                                    || string.IsNullOrEmpty(job.RecruiterID)
                                    || (job.BranchID != null && branchIds.Contains(job.BranchID))
                                join position in _context.Positions.AsNoTracking() on job.PositionID equals position.PositionID into positionGroup
                                from position in positionGroup.DefaultIfEmpty()
                                join category in _context.Categories.AsNoTracking() on job.CategoryID equals category.CategoryID into categoryGroup
                                from category in categoryGroup.DefaultIfEmpty()
                                orderby job.CreatedAt descending
                                select new
                                {
                                    jobId = job.JobID,
                                    positionId = job.PositionID,
                                    jobLevelId = job.JobLevelID,
                                    branchId = job.BranchID,
                                    categoryId = job.CategoryID ?? (position != null ? position.CategoryID : null),
                                    jobTitle = position != null ? position.PositionName : "Tin tuyển dụng chưa cập nhật vị trí",
                                    status = job.Status,
                                    createdAt = job.CreatedAt,
                                    deadline = job.Deadline,
                                    viewCount = job.ViewCount,
                                    categoryName = category != null ? category.Name : "Lĩnh vực khác",
                                    unreadCount = unreadCounts.ContainsKey(job.JobID) ? unreadCounts[job.JobID] : 0
                                }).ToListAsync();

            var hrJobs = allHrJobs
                .Where(job => IsCategoryMatched(job.categoryId, NormalizeFilterId(categoryId)))
                .Where(job => IsFilterMatched(job.positionId, NormalizeFilterId(positionId)))
                .Where(job => IsFilterMatched(job.jobLevelId, NormalizeFilterId(jobLevelId)))
                .Where(job => IsFilterMatched(job.branchId, NormalizeFilterId(branchId)))
                .Where(job => IsFilterMatched(job.jobId, NormalizeFilterId(jobId)))
                .ToList();

            var hrJobIds = hrJobs.Select(job => job.jobId).ToList();

            if (string.IsNullOrWhiteSpace(jobId) == false && rawHrJobIds.Contains(jobId) == false)
            {
                return new
                {
                    isSuccess = false,
                    message = "Tin tuyển dụng không thuộc quyền quản lý của HR hiện tại."
                };
            }

            var applicationQuery = from application in _context.Applications.AsNoTracking()
                                   where hrJobIds.Contains(application.JobID)
                                   join cv in _context.CandidateCVs.AsNoTracking() on application.CVID equals cv.CVID
                                   join candidate in _context.Candidates.AsNoTracking() on cv.CandidateID equals candidate.CandidateID
                                   join account in _context.Accounts.AsNoTracking() on candidate.AccountID equals account.AccountID into accountGroup
                                   from account in accountGroup.DefaultIfEmpty()
                                   join job in _context.JobPostings.AsNoTracking() on application.JobID equals job.JobID
                                   join position in _context.Positions.AsNoTracking() on job.PositionID equals position.PositionID into positionGroup
                                   from position in positionGroup.DefaultIfEmpty()
                                   join ai in _context.AIEvaluations.AsNoTracking() on application.ApplicationID equals ai.ApplicationID into aiGroup
                                   from ai in aiGroup.DefaultIfEmpty()
                                   select new DashboardApplicationItem
                                   {
                                       ApplicationId = application.ApplicationID,
                                       JobId = application.JobID,
                                       Status = application.Status,
                                       AppliedAt = application.AppliedAt,
                                       CandidateId = candidate.CandidateID,
                                       CandidateName = candidate.FullName,
                                       Email = account != null ? account.Email : null,
                                       CvExtractedSkills = cv.CVExtractedSkills,
                                       Degree = cv.Degree,
                                       University = cv.University,
                                       YearsOfExperience = cv.YearsOfExperience,
                                       PositionName = position != null ? position.PositionName : null,
                                       FitScore = ai != null ? ai.FitScore : null,
                                       MatchedSkills = ai != null ? ai.MatchedSkills : null,
                                       Classification = ai != null ? ai.Classification : null
                                   };

            DateTime? minAppliedAt = GetMinAppliedAtByTimeRange(timeRange);

            if (minAppliedAt.HasValue == true)
            {
                applicationQuery = applicationQuery.Where(item => item.AppliedAt >= minAppliedAt.Value);
            }

            var dashboardApplications = hrJobIds.Count == 0
                ? new List<DashboardApplicationItem>()
                : await applicationQuery.ToListAsync();

            var selectedApplicationIds = dashboardApplications
                .Select(item => item.ApplicationId)
                .ToList();
            var (todayStartUtc, todayEndUtc) = VietnamTimeService.GetUtcDayRange();
            var todayStatusEvents = selectedApplicationIds.Count == 0
                ? new List<ApplicationStatusHistory>()
                : await _context.ApplicationStatusHistories
                    .AsNoTracking()
                    .Where(history => selectedApplicationIds.Contains(history.ApplicationID)
                        && history.ChangedAtUtc >= todayStartUtc
                        && history.ChangedAtUtc < todayEndUtc)
                    .ToListAsync();
            int applicationsToday = todayStatusEvents
                .Where(history => history.ToStatus == ApplicationStatuses.Applied)
                .Select(history => history.ApplicationID)
                .Distinct()
                .Count();
            int statusChangesToday = todayStatusEvents
                .Count(history => history.FromStatus != history.ToStatus && history.FromStatus != string.Empty);

            var totalJobs = hrJobIds.Count;
            var totalApplications = dashboardApplications.Count;
            var newApplications = dashboardApplications.Count(item => MapApplicationStage(item.Status) == "applied");

            var evaluatedApplications = dashboardApplications
                .Where(item => item.FitScore.HasValue)
                .ToList();

            decimal averageFitScore = 0;

            if (evaluatedApplications.Count > 0)
            {
                averageFitScore = Math.Round(evaluatedApplications.Average(item => item.FitScore!.Value), 1);
            }

            var totalViews = hrJobs.Sum(job => job.viewCount);
            if (string.IsNullOrWhiteSpace(jobId) == false)
            {
                totalViews = hrJobs.Where(job => job.jobId == jobId).Sum(job => job.viewCount);
            }

            double applicationRate = totalViews > 0 ? Math.Round((double)totalApplications / totalViews * 100, 1) : 0;

            // Calculate Average Time-to-Hire (days from application to interview schedule)
            double avgTimeToHireDays = 0;
            var interviewAppIds = dashboardApplications
                .Select(item => item.ApplicationId)
                .ToList();

            var interviewSchedulesForHr = interviewAppIds.Count == 0
                ? new List<(string ApplicationID, DateTime InterviewDate)>().Select(x => new { x.ApplicationID, x.InterviewDate }).ToList()
                : await _context.InterviewSchedules
                    .AsNoTracking()
                    .Where(s => interviewAppIds.Contains(s.ApplicationID))
                    .Select(s => new { s.ApplicationID, s.InterviewDate })
                    .ToListAsync();

            if (interviewSchedulesForHr.Count > 0)
            {
                var daysList = new List<double>();
                foreach (var s in interviewSchedulesForHr)
                {
                    var appItem = dashboardApplications.FirstOrDefault(a => a.ApplicationId == s.ApplicationID);
                    if (appItem != null)
                    {
                        var diff = (s.InterviewDate - appItem.AppliedAt).TotalDays;
                        if (diff >= 0) daysList.Add(diff);
                    }
                }
                if (daysList.Count > 0)
                {
                    avgTimeToHireDays = Math.Round(daysList.Average(), 1);
                }
            }

            // Calculate Application Growth Trend (last 14 days)
            var applicationTrend = new List<object>();
            var today = VietnamTimeService.NowLocal.Date;
            var (trendStartUtc, _) = VietnamTimeService.GetUtcDayRange(today.AddDays(-13));
            var recentAppliedEvents = await _context.ApplicationStatusHistories
                .AsNoTracking()
                .Where(history => selectedApplicationIds.Contains(history.ApplicationID)
                    && history.ToStatus == ApplicationStatuses.Applied
                    && history.ChangedAtUtc >= trendStartUtc
                    && history.ChangedAtUtc < todayEndUtc)
                .Select(history => new { history.ApplicationID, history.ChangedAtUtc })
                .ToListAsync();
            for (int i = 13; i >= 0; i--)
            {
                var targetDate = today.AddDays(-i);
                int count = recentAppliedEvents
                    .Where(item => VietnamTimeService.ToLocal(item.ChangedAtUtc).Date == targetDate)
                    .Select(item => item.ApplicationID)
                    .Distinct()
                    .Count();
                applicationTrend.Add(new
                {
                    date = targetDate.ToString("dd/MM"),
                    count
                });
            }

            // Fetch Upcoming Interviews (next 5 schedules)
            var upcomingInterviews = hrJobIds.Count == 0
                ? new List<object>()
                : (await (from schedule in _context.InterviewSchedules.AsNoTracking()
                                            join app in _context.Applications.AsNoTracking() on schedule.ApplicationID equals app.ApplicationID
                                            where hrJobIds.Contains(app.JobID) && schedule.InterviewDate >= DateTime.Now.AddHours(-12)
                                            join cv in _context.CandidateCVs.AsNoTracking() on app.CVID equals cv.CVID
                                            join cand in _context.Candidates.AsNoTracking() on cv.CandidateID equals cand.CandidateID into candGroup
                                            from cand in candGroup.DefaultIfEmpty()
                                            join job in _context.JobPostings.AsNoTracking() on app.JobID equals job.JobID
                                            join pos in _context.Positions.AsNoTracking() on job.PositionID equals pos.PositionID into posGroup
                                            from pos in posGroup.DefaultIfEmpty()
                                            orderby schedule.InterviewDate ascending
                                            select new
                                            {
                                                scheduleId = schedule.ScheduleID,
                                                candidateName = cand != null && !string.IsNullOrWhiteSpace(cand.FullName) ? cand.FullName : (cv.ExtractedEmail ?? "Ứng viên"),
                                                jobTitle = pos != null ? pos.PositionName : "Vị trí tuyển dụng",
                                                interviewDate = schedule.InterviewDate,
                                                format = schedule.Format,
                                                locationOrLink = schedule.LocationOrLink,
                                                notes = schedule.Notes
                                            })
                                            .Take(5)
                                            .ToListAsync()).Cast<object>().ToList();

            var funnel = new
            {
                applied = dashboardApplications.Count(item => MapApplicationStage(item.Status) == "applied"),
                reviewing = dashboardApplications.Count(item => MapApplicationStage(item.Status) == "reviewing"),
                interview = dashboardApplications.Count(item => MapApplicationStage(item.Status) == "interview"),
                offer = dashboardApplications.Count(item => MapApplicationStage(item.Status) == "offer"),
                rejected = dashboardApplications.Count(item => MapApplicationStage(item.Status) == "rejected")
            };

            var todayDate = DateTime.Now.Date;
            int activeJobs = hrJobs.Count(job => job.status == "Published" && job.deadline.Date >= todayDate);
            int pendingJobs = hrJobs.Count(job => job.status == "Pending");
            int closedJobs = hrJobs.Count(job =>
                job.status == "Closed" ||
                job.status == "Archived" ||
                (job.status == "Published" && job.deadline.Date < todayDate));
            int rejectedJobs = hrJobs.Count(job => job.status == "Rejected");

            var quickMetrics = new
            {
                totalJobs,
                activeJobs,
                pendingJobs,
                closedJobs,
                rejectedJobs,
                totalApplications,
                newApplications,
                averageFitScore,
                totalViews,
                applicationRate,
                avgTimeToHireDays,
                applicationsToday,
                statusChangesToday
            };

            var skillCloudData = BuildSkillCloudData(dashboardApplications);
            var fitScoreDistribution = BuildFitScoreDistribution(evaluatedApplications);
            var topCandidates = BuildTopCandidates(evaluatedApplications);
            var degreeData = BuildDegreeData(dashboardApplications);
            var universityData = BuildUniversityData(dashboardApplications);
            var experienceData = BuildExperienceData(dashboardApplications);

            var hrResponse = new
            {
                isSuccess = true,
                message = "Lấy thống kê HR Dashboard thành công.",
                selectedCategoryId = NormalizeFilterId(categoryId),
                selectedPositionId = NormalizeFilterId(positionId),
                selectedJobLevelId = NormalizeFilterId(jobLevelId),
                selectedBranchId = NormalizeFilterId(branchId),
                selectedJobId = NormalizeFilterId(jobId),
                quickMetrics,
                funnel,
                applicationTrend,
                upcomingInterviews,
                jobOptions = allHrJobs,
                positionOptions = allHrJobs.GroupBy(job => new { job.positionId, job.jobTitle }).Select(group => new { id = group.Key.positionId, name = group.Key.jobTitle }).OrderBy(item => item.name).ToList(),
                jobLevelOptions = await GetCachedJobLevelsAsync(),
                branchOptions = await GetCachedBranchesAsync(),
                totalApplications,
                newApplications,
                averageFitScore,

                skillCloudData,
                fitScoreDistribution,
                topCandidates,

                degreeData,
                expData = experienceData,
                experienceData,
                universityData
            };

            _cache.Set(cacheKey, hrResponse, DashboardCacheTtl);
            return hrResponse;
        }

        private sealed class DashboardApplicationItem
        {
            public string ApplicationId { get; set; } = "";
            public string JobId { get; set; } = "";
            public string Status { get; set; } = "";
            public DateTime AppliedAt { get; set; }
            public string CandidateId { get; set; } = "";
            public string CandidateName { get; set; } = "";
            public string? Email { get; set; }
            public string? CvExtractedSkills { get; set; }
            public string? Degree { get; set; }
            public string? University { get; set; }
            public double? YearsOfExperience { get; set; }
            public string? PositionName { get; set; }
            public decimal? FitScore { get; set; }
            public string? MatchedSkills { get; set; }
            public string? Classification { get; set; }
        }

        private sealed class AdminDashboardJobItem
        {
            public string JobId { get; set; } = "";
            public string? PositionId { get; set; }
            public string PositionName { get; set; } = "Chưa cập nhật vị trí";
            public string? JobLevelId { get; set; }
            public string? BranchId { get; set; }
            public string Status { get; set; } = "";
            public DateTime? StartDate { get; set; }
            public DateTime Deadline { get; set; }
            public DateTime CreatedAt { get; set; }
            public string? CategoryId { get; set; }
            public string CategoryName { get; set; } = "Chưa phân loại";
        }

        private sealed class AdminDashboardApplicationItem
        {
            public string ApplicationId { get; set; } = "";
            public string JobId { get; set; } = "";
            public string? PositionId { get; set; }
            public string? JobLevelId { get; set; }
            public string? BranchId { get; set; }
            public string ApplicationStatus { get; set; } = "";
            public DateTime AppliedAt { get; set; }
            public string CvId { get; set; } = "";
            public string CvFilePath { get; set; } = "";
            public bool HasRawText { get; set; }
            public bool HasExtractedSkills { get; set; }
            public string? AiEvaluationId { get; set; }
            public decimal? AiFitScore { get; set; }
            public DateTime? AiEvaluatedAt { get; set; }
            public string? CategoryId { get; set; }
            public string CategoryName { get; set; } = "Chưa phân loại";
        }

    }
}
