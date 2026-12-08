using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using RecruitmentBackend.Data;
using RecruitmentBackend.DTOs.Requests;
using RecruitmentBackend.DTOs.Responses;
using RecruitmentBackend.Interfaces;
using RecruitmentBackend.Models;

namespace RecruitmentBackend.Services
{
    public partial class JobService
    {
        public async Task<IEnumerable<object>> GetJobsByRecruiterAsync(string accountId)
        {
            var recruiter = await RecruiterProfileHelper.EnsureRecruiterAsync(_context, accountId);
            if (recruiter == null) return new List<object>();

            DateTime today = JobLifecyclePolicy.TodayVietnam;

            var branchIds = await _context.RecruiterBranches
                .Where(rb => rb.RecruiterID == recruiter.RecruiterID)
                .Select(rb => rb.BranchID)
                .ToListAsync();

            var rawJobs = await (from j in _context.JobPostings.AsNoTracking()
                          join p in _context.Positions.AsNoTracking() on j.PositionID equals p.PositionID into pj
                          from p in pj.DefaultIfEmpty()
                          join c in _context.Categories.AsNoTracking() on p.CategoryID equals c.CategoryID into cj
                          from c in cj.DefaultIfEmpty()
                          join jl in _context.JobLevels.AsNoTracking() on j.JobLevelID equals jl.JobLevelID into jlj
                          from jl in jlj.DefaultIfEmpty()
                          join b in _context.Branches.AsNoTracking() on j.BranchID equals b.BranchID into bj
                          from b in bj.DefaultIfEmpty()
                          where j.RecruiterID == recruiter.RecruiterID || string.IsNullOrEmpty(j.RecruiterID) || branchIds.Contains(j.BranchID)
                          orderby j.CreatedAt descending
                          select new {
                              id = j.JobID,
                              title = !string.IsNullOrWhiteSpace(j.Title) ? j.Title : (p != null ? p.PositionName : "Vị trí tuyển dụng"),
                              rawTitle = j.Title ?? string.Empty,
                              description = j.JobDescription,
                              requirements = j.JobRequirement,
                              salaryRange = (j.SalaryMin == 0 && j.SalaryMax == 0) ? "Thỏa thuận" : (j.SalaryMax == 0 ? j.SalaryMin + " triệu" : j.SalaryMin + " - " + j.SalaryMax + " triệu"),
                              createdAt = j.CreatedAt,
                              deadline = j.Deadline,
                              startDate = j.StartDate,
                              maxCandidates = j.MaxCandidates,
                              viewCount = j.ViewCount,
                               status = j.Status,
                               rejectReason = j.RejectReason,
                               isApproved = j.Status == "Published",
                               isExpired = (j.Status == "Published" || j.Status == "Closed") && j.Deadline.Date < today,
                               isRecruiting = j.Status == "Published" &&
                                   (!j.StartDate.HasValue || j.StartDate.Value.Date <= today) &&
                                   j.Deadline.Date >= today,
                               lifecycleStatus = j.Status == "Pending" ? JobLifecyclePolicy.Pending
                                   : j.Status == "Rejected" ? JobLifecyclePolicy.Rejected
                                   : j.Status == "Flagged" ? JobLifecyclePolicy.Flagged
                                   : j.Status == "Archived" ? JobLifecyclePolicy.Archived
                                   : (j.Status == "Published" || j.Status == "Closed") && j.Deadline.Date < today ? JobLifecyclePolicy.Expired
                                   : (j.Status == "Closed" || j.Status == "Locked") ? JobLifecyclePolicy.Closed
                                   : j.Status == "Published" && j.StartDate.HasValue && j.StartDate.Value.Date > today ? JobLifecyclePolicy.Scheduled
                                   : j.Status == "Published" ? JobLifecyclePolicy.Recruiting
                                   : j.Status,
                               repostedFromJobId = j.RepostedFromJobID,
                               campaignGroupId = j.CampaignGroupID,
                               recruitmentRound = j.RecruitmentRound,
                               position = p != null ? new { id = p.PositionID, name = p.PositionName } : null,
                              branch = b != null ? new { id = b.BranchID, name = b.BranchName } : null,
                              category = c != null ? new { id = c.CategoryID, name = c.Name, parentId = c.ParentId } : null,
                              jobLevel = jl != null ? new { id = jl.JobLevelID, name = jl.Name } : null
                          }).ToListAsync();

            var jobIds = rawJobs.Select(j => j.id).ToList();
            var statsByJobId = await BuildJobTrackingStatsAsync(jobIds);

            return rawJobs.Select(j =>
            {
                statsByJobId.TryGetValue(j.id, out var stats);
                stats ??= new RecruiterCampaignStatsDto();
                int daysSincePosted = Math.Max(0, (today - j.createdAt.Date).Days);
                int daysRemaining = Math.Max(0, (j.deadline.Date - today).Days);

                return (object)new
                {
                    j.id,
                    j.title,
                    j.rawTitle,
                    j.description,
                    j.requirements,
                    j.salaryRange,
                    j.createdAt,
                    j.deadline,
                    j.startDate,
                    j.maxCandidates,
                    j.viewCount,
                    j.status,
                    j.rejectReason,
                    j.isApproved,
                    j.isExpired,
                    j.isRecruiting,
                    j.lifecycleStatus,
                    daysSincePosted,
                    daysRemaining,
                    totalApplications = stats.Total,
                    unreadCount = stats.UnreadCount,
                    reviewedCount = stats.ReviewedCount,
                    interviewCount = stats.InterviewCount,
                    offerCount = stats.OfferCount,
                    rejectedCount = stats.RejectedCount,
                    highFitCount = stats.HighFitCount,
                    averageFitScore = stats.AverageFitScore,
                    stats,
                    j.repostedFromJobId,
                    j.campaignGroupId,
                    j.recruitmentRound,
                    j.position,
                    j.branch,
                    j.category,
                    j.jobLevel
                };
            }).ToList();
        }

        public async Task<IReadOnlyList<RecruiterCampaignSummaryDto>> GetRecruiterCampaignSummariesAsync(string accountId)
        {
            if (string.IsNullOrWhiteSpace(accountId))
            {
                return Array.Empty<RecruiterCampaignSummaryDto>();
            }

            var recruiter = await _context.Recruiters
                .AsNoTracking()
                .FirstOrDefaultAsync(item => item.AccountID == accountId);

            if (recruiter == null)
            {
                return Array.Empty<RecruiterCampaignSummaryDto>();
            }

            var branchIds = await _context.RecruiterBranches
                .AsNoTracking()
                .Where(item => item.RecruiterID == recruiter.RecruiterID)
                .Select(item => item.BranchID)
                .ToListAsync();

            DateTime today = JobLifecyclePolicy.TodayVietnam;
            var campaigns = await (
                from job in _context.JobPostings.AsNoTracking()
                join position in _context.Positions.AsNoTracking()
                    on job.PositionID equals position.PositionID into positionGroup
                from position in positionGroup.DefaultIfEmpty()
                join category in _context.Categories.AsNoTracking()
                    on position.CategoryID equals category.CategoryID into categoryGroup
                from category in categoryGroup.DefaultIfEmpty()
                join branch in _context.Branches.AsNoTracking()
                    on job.BranchID equals branch.BranchID into branchGroup
                from branch in branchGroup.DefaultIfEmpty()
                join level in _context.JobLevels.AsNoTracking()
                    on job.JobLevelID equals level.JobLevelID into levelGroup
                from level in levelGroup.DefaultIfEmpty()
                where job.RecruiterID == recruiter.RecruiterID ||
                      string.IsNullOrEmpty(job.RecruiterID) ||
                      branchIds.Contains(job.BranchID)
                orderby job.CreatedAt descending
                select new RecruiterCampaignSummaryDto
                {
                    Id = job.JobID,
                    Title = !string.IsNullOrWhiteSpace(job.Title) ? job.Title : (position != null ? position.PositionName : "Vị trí tuyển dụng"),
                    Status = job.Status,
                    LifecycleStatus = job.Status == "Pending" ? JobLifecyclePolicy.Pending
                        : job.Status == "Rejected" ? JobLifecyclePolicy.Rejected
                        : job.Status == "Flagged" ? JobLifecyclePolicy.Flagged
                        : job.Status == "Archived" ? JobLifecyclePolicy.Archived
                        : (job.Status == "Published" || job.Status == "Closed") && job.Deadline.Date < today ? JobLifecyclePolicy.Expired
                        : (job.Status == "Closed" || job.Status == "Locked") ? JobLifecyclePolicy.Closed
                        : job.Status == "Published" && job.StartDate.HasValue && job.StartDate.Value.Date > today ? JobLifecyclePolicy.Scheduled
                        : job.Status == "Published" ? JobLifecyclePolicy.Recruiting
                        : job.Status,
                    CreatedAt = job.CreatedAt,
                    StartDate = job.StartDate,
                    Deadline = job.Deadline,
                    ViewCount = job.ViewCount,
                    RecruitmentRound = job.RecruitmentRound,
                    Position = position == null ? null : new RecruiterCampaignLookupDto
                    {
                        Id = position.PositionID,
                        Name = position.PositionName
                    },
                    Category = category == null ? null : new RecruiterCampaignLookupDto
                    {
                        Id = category.CategoryID,
                        Name = category.Name
                    },
                    Branch = branch == null ? null : new RecruiterCampaignLookupDto
                    {
                        Id = branch.BranchID,
                        Name = branch.BranchName
                    },
                    JobLevel = level == null ? null : new RecruiterCampaignLookupDto
                    {
                        Id = level.JobLevelID,
                        Name = level.Name
                    },
                    Stats = new RecruiterCampaignStatsDto()
                }
            ).ToListAsync();

            if (campaigns.Count == 0)
            {
                return campaigns;
            }

            var campaignIds = campaigns.Select(item => item.Id).ToList();
            var statsByJobId = await BuildJobTrackingStatsAsync(campaignIds);

            foreach (var campaign in campaigns)
            {
                campaign.DaysSincePosted = Math.Max(0, (today - campaign.CreatedAt.Date).Days);
                campaign.DaysRemaining = campaign.Deadline.HasValue
                    ? Math.Max(0, (campaign.Deadline.Value.Date - today).Days)
                    : 0;
                campaign.IsExpired = (campaign.Status == "Published" || campaign.Status == "Closed")
                    && campaign.Deadline.HasValue
                    && campaign.Deadline.Value.Date < today;

                if (!statsByJobId.TryGetValue(campaign.Id, out var stats))
                {
                    stats = new RecruiterCampaignStatsDto();
                }

                campaign.Stats = stats;
                campaign.TotalApplications = stats.Total;
                campaign.UnreadCount = stats.UnreadCount;
                campaign.ReviewedCount = stats.ReviewedCount;
                campaign.InterviewCount = stats.InterviewCount;
                campaign.OfferCount = stats.OfferCount;
                campaign.RejectedCount = stats.RejectedCount;
                campaign.HighFitCount = stats.HighFitCount;
                campaign.AverageFitScore = stats.AverageFitScore;
            }

            return campaigns;
        }

        private async Task<Dictionary<string, RecruiterCampaignStatsDto>> BuildJobTrackingStatsAsync(List<string> jobIds)
        {
            if (jobIds.Count == 0)
            {
                return new Dictionary<string, RecruiterCampaignStatsDto>();
            }

            var statusStats = await _context.Applications
                .AsNoTracking()
                .Where(application => jobIds.Contains(application.JobID))
                .GroupBy(application => application.JobID)
                .Select(group => new
                {
                    JobId = group.Key,
                    Total = group.Count(),
                    UnreadCount = group.Count(application => application.Status == "Applied"),
                    ReviewedCount = group.Count(application => application.Status == "Reviewing" || application.Status == "Shortlisted"),
                    InterviewCount = group.Count(application => application.Status == "Interview"),
                    Offers = group.Count(application => application.Status == "Offer"),
                    Hired = group.Count(application => application.Status == "Hired"),
                    RejectedCount = group.Count(application => application.Status == "Rejected")
                })
                .ToDictionaryAsync(item => item.JobId);

            var aiStats = await (
                from application in _context.Applications.AsNoTracking()
                join evaluation in _context.AIEvaluations.AsNoTracking()
                    on application.ApplicationID equals evaluation.ApplicationID
                where jobIds.Contains(application.JobID)
                group evaluation by application.JobID into groupEval
                select new
                {
                    JobId = groupEval.Key,
                    HighFitCount = groupEval.Count(e => e.FitScore >= 70m),
                    AverageFitScore = groupEval.Average(e => e.FitScore)
                }
            ).ToDictionaryAsync(item => item.JobId);

            var result = new Dictionary<string, RecruiterCampaignStatsDto>(jobIds.Count);
            foreach (var jobId in jobIds)
            {
                statusStats.TryGetValue(jobId, out var status);
                aiStats.TryGetValue(jobId, out var ai);

                int offers = status?.Offers ?? 0;
                int hired = status?.Hired ?? 0;
                int unread = status?.UnreadCount ?? 0;
                int interview = status?.InterviewCount ?? 0;

                result[jobId] = new RecruiterCampaignStatsDto
                {
                    Total = status?.Total ?? 0,
                    NewApplications = unread,
                    UnreadCount = unread,
                    ReviewedCount = status?.ReviewedCount ?? 0,
                    Interviewing = interview,
                    InterviewCount = interview,
                    Offers = offers,
                    Hired = hired,
                    OfferCount = offers + hired,
                    RejectedCount = status?.RejectedCount ?? 0,
                    HighFitCount = ai?.HighFitCount ?? 0,
                    AverageFitScore = ai != null ? Math.Round(ai.AverageFitScore, 1) : 0m
                };
            }

            return result;
        }

        private static readonly HashSet<string> AllowedCriterionTypes = new(StringComparer.OrdinalIgnoreCase)
        {
            "SKILL", "TOTAL_EXPERIENCE", "SKILL_EXPERIENCE", "EDUCATION",
            "CERTIFICATION", "LANGUAGE", "LOCATION_WORK_MODE", "CUSTOM"
        };

        private static readonly HashSet<string> AllowedPriorityLevels = new(StringComparer.OrdinalIgnoreCase)
        {
            "REQUIRED", "PREFERRED", "BONUS"
        };

        private static readonly HashSet<string> AllowedOperators = new(StringComparer.OrdinalIgnoreCase)
        {
            "EXISTS", "MINIMUM", "MAXIMUM", "EQUALS", "IN"
        };

        private static void ValidateStructuredCriteria(IReadOnlyCollection<JobCriterionRequest> criteria)
        {
            var duplicatedName = criteria
                .GroupBy(criterion => criterion.Name.Trim(), StringComparer.OrdinalIgnoreCase)
                .FirstOrDefault(group => group.Count() > 1)?.Key;
            if (!string.IsNullOrWhiteSpace(duplicatedName))
                throw new Exception($"Tiêu chí '{duplicatedName}' đang bị trùng lặp.");

            foreach (var criterion in criteria)
            {
                var criterionType = NormalizeOption(criterion.CriterionType, "CUSTOM");
                var priorityLevel = NormalizeOption(criterion.PriorityLevel, "PREFERRED");
                var criterionOperator = NormalizeOption(criterion.Operator, "EXISTS");

                if (!AllowedCriterionTypes.Contains(criterionType))
                    throw new Exception($"Loại của tiêu chí '{criterion.Name}' không hợp lệ.");
                if (!AllowedPriorityLevels.Contains(priorityLevel))
                    throw new Exception($"Mức độ của tiêu chí '{criterion.Name}' không hợp lệ.");
                if (!AllowedOperators.Contains(criterionOperator))
                    throw new Exception($"Điều kiện của tiêu chí '{criterion.Name}' không hợp lệ.");
                if (criterionOperator is "MINIMUM" or "MAXIMUM" or "EQUALS" or "IN"
                    && string.IsNullOrWhiteSpace(criterion.TargetValue)
                    && criterion.MinDurationMonths is null)
                {
                    throw new Exception($"Tiêu chí '{criterion.Name}' cần có giá trị yêu cầu hoặc thời lượng tối thiểu.");
                }
            }
        }

        private static JobCriterion CreateCriterionEntity(
            JobCriterionRequest criterion,
            string jobId,
            int index)
        {
            return new JobCriterion
            {
                CriterionID = Guid.NewGuid().ToString(),
                JobID = jobId,
                Name = criterion.Name.Trim(),
                Weight = criterion.Weight,
                CriterionGroupId = NormalizeNullable(criterion.CriterionGroupId),
                CriterionType = NormalizeOption(criterion.CriterionType, "CUSTOM"),
                PriorityLevel = NormalizeOption(criterion.PriorityLevel, "PREFERRED"),
                Operator = NormalizeOption(criterion.Operator, "EXISTS"),
                TargetValue = NormalizeNullable(criterion.TargetValue) ?? criterion.Name.Trim(),
                MinDurationMonths = criterion.MinDurationMonths,
                EvidenceSources = NormalizeNullable(criterion.EvidenceSources)
                    ?? "SKILLS,EXPERIENCE,PROJECTS",
                EvaluationGuidance = NormalizeNullable(criterion.EvaluationGuidance),
                DisplayOrder = criterion.DisplayOrder ?? index,
                IsActive = true
            };
        }

        private static string BuildCriterionSignature(JobCriterion criterion)
        {
            return string.Join('|',
                criterion.Name.Trim(),
                criterion.Weight,
                NormalizeNullable(criterion.CriterionGroupId),
                NormalizeOption(criterion.CriterionType, "CUSTOM"),
                NormalizeOption(criterion.PriorityLevel, "PREFERRED"),
                NormalizeOption(criterion.Operator, "EXISTS"),
                NormalizeNullable(criterion.TargetValue) ?? criterion.Name.Trim(),
                criterion.MinDurationMonths,
                NormalizeNullable(criterion.EvidenceSources) ?? "SKILLS,EXPERIENCE,PROJECTS",
                NormalizeNullable(criterion.EvaluationGuidance));
        }

        private static string BuildCriterionSignature(JobCriterionRequest criterion)
        {
            return string.Join('|',
                criterion.Name.Trim(),
                criterion.Weight,
                NormalizeNullable(criterion.CriterionGroupId),
                NormalizeOption(criterion.CriterionType, "CUSTOM"),
                NormalizeOption(criterion.PriorityLevel, "PREFERRED"),
                NormalizeOption(criterion.Operator, "EXISTS"),
                NormalizeNullable(criterion.TargetValue) ?? criterion.Name.Trim(),
                criterion.MinDurationMonths,
                NormalizeNullable(criterion.EvidenceSources) ?? "SKILLS,EXPERIENCE,PROJECTS",
                NormalizeNullable(criterion.EvaluationGuidance));
        }

        private static string NormalizeOption(string? value, string fallback)
        {
            return string.IsNullOrWhiteSpace(value) ? fallback : value.Trim().ToUpperInvariant();
        }

        private static string? NormalizeNullable(string? value)
        {
            return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }

        private static (DateTime? StartDate, DateTime Deadline) NormalizeRecruitmentDates(
            DateTime? requestedStartDate,
            DateTime? requestedDeadline)
        {
            DateTime today = JobLifecyclePolicy.TodayVietnam;
            DateTime? startDate = requestedStartDate?.Date;
            DateTime deadline = (requestedDeadline ?? today.AddDays(30)).Date;

            if (deadline < today)
            {
                throw new Exception("Hạn tuyển dụng không được nằm trước ngày hiện tại theo múi giờ Việt Nam.");
            }

            if (startDate.HasValue && deadline < startDate.Value)
            {
                throw new Exception("Hạn tuyển dụng phải bằng hoặc sau ngày bắt đầu tuyển.");
            }

            return (startDate, deadline);
        }
    }
}
