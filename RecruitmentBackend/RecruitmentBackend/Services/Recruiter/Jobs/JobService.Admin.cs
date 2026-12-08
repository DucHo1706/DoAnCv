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
        public async Task<IEnumerable<object>> GetAdminJobsAsync()
        {
            var defaultRecruiter = await _context.Recruiters.FirstOrDefaultAsync();
            DateTime today = JobLifecyclePolicy.TodayVietnam;

            var rawJobs = await (from j in _context.JobPostings
                                 join p in _context.Positions on j.PositionID equals p.PositionID into pj
                                 from p in pj.DefaultIfEmpty()
                                 join b in _context.Branches on j.BranchID equals b.BranchID into bj
                                 from b in bj.DefaultIfEmpty()
                                 join r in _context.Recruiters on j.RecruiterID equals r.RecruiterID into rj
                                 from r in rj.DefaultIfEmpty()
                                 join acc in _context.Accounts on r.AccountID equals acc.AccountID into accj
                                 from acc in accj.DefaultIfEmpty()
                                 join c in _context.Categories on p.CategoryID equals c.CategoryID into cj
                                 from c in cj.DefaultIfEmpty()
                                 orderby j.CreatedAt descending
                                 select new {
                                     id = j.JobID,
                                     salaryRange = (j.SalaryMin == 0 && j.SalaryMax == 0) ? "Thỏa thuận" : (j.SalaryMax == 0 ? j.SalaryMin + " triệu" : j.SalaryMin + " - " + j.SalaryMax + " triệu"),
                                     createdAt = j.CreatedAt,
                                     deadline = j.Deadline,
                                     startDate = j.StartDate,
                                     maxCandidates = j.MaxCandidates,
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
                                      description = j.JobDescription,
                                     requirements = j.JobRequirement,
                                     position = p != null ? new { id = p.PositionID, name = p.PositionName, categoryId = p.CategoryID } : null,
                                     branch = b != null ? new { id = b.BranchID, name = b.BranchName } : null,
                                     category = c != null ? new { id = c.CategoryID, name = c.Name } : null,
                                     recruiter = r != null ? new { id = r.RecruiterID, name = r.FullName, email = acc != null ? acc.Email : "" } :
                                                 (defaultRecruiter != null ? new { id = defaultRecruiter.RecruiterID, name = defaultRecruiter.FullName, email = "" } :
                                                 new { id = "", name = "Chưa gán HR", email = "" })
                                 }).ToListAsync();

            return rawJobs;
        }

        public async Task<bool> ToggleJobStatusAsync(string jobId)
        {
            var job = await _context.JobPostings.FindAsync(jobId);
            if (job == null || (job.Status != "Published" && job.Status != "Closed")) return false;

            if (JobLifecyclePolicy.IsExpired(job)) return false;

            // Nếu đang mở thì khóa, nếu đang khóa thì mở lại
            job.Status = job.Status == "Published" ? "Closed" : "Published";
            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<bool> ToggleRecruiterJobStatusAsync(string jobId, string accountId)
        {
            var recruiter = await _context.Recruiters.FirstOrDefaultAsync(r => r.AccountID == accountId);
            if (recruiter == null) return false;

            var job = await _context.JobPostings.FindAsync(jobId);
            if (job == null || (job.Status != "Published" && job.Status != "Closed")) return false;

            if (JobLifecyclePolicy.IsExpired(job)) return false;

            var isDirectOwner = job.RecruiterID == recruiter.RecruiterID;
            var isAssignedToBranch = await _context.RecruiterBranches.AnyAsync(rb => 
                rb.RecruiterID == recruiter.RecruiterID && rb.BranchID == job.BranchID);

            if (!isDirectOwner && !isAssignedToBranch) return false;

            job.Status = job.Status == "Published" ? "Closed" : "Published";
            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<object?> ReviewJobAsync(string jobId, string accountId, bool isAdmin)
        {
            DateTime today = JobLifecyclePolicy.TodayVietnam;
            if (!isAdmin)
            {
                var recruiter = await _context.Recruiters.FirstOrDefaultAsync(r => r.AccountID == accountId);
                if (recruiter == null) return null;
                var ownedJob = await _context.JobPostings.FindAsync(jobId);
                if (ownedJob == null) return null;
                var assigned = await _context.RecruiterBranches.AnyAsync(rb => rb.RecruiterID == recruiter.RecruiterID && rb.BranchID == ownedJob.BranchID);
                if (ownedJob.RecruiterID != recruiter.RecruiterID && !assigned) return null;
            }
            var query = from j in _context.JobPostings
                        join p in _context.Positions on j.PositionID equals p.PositionID into pj
                        from p in pj.DefaultIfEmpty()
                        join b in _context.Branches on j.BranchID equals b.BranchID into bj
                        from b in bj.DefaultIfEmpty()
                        join c in _context.Categories on p.CategoryID equals c.CategoryID into cj
                        from c in cj.DefaultIfEmpty()
                        join jl in _context.JobLevels on j.JobLevelID equals jl.JobLevelID into jlj
                        from jl in jlj.DefaultIfEmpty()
                        where j.JobID == jobId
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
                            category = c != null ? new { id = c.CategoryID, name = c.Name } : null,
                            jobLevel = jl != null ? new { id = jl.JobLevelID, name = jl.Name } : null,
                            viewCount = j.ViewCount
                        };

            var jobInfo = await query.FirstOrDefaultAsync();
            if (jobInfo == null) return null;

            var criteria = await _context.JobCriteria
                .Where(c => c.JobID == jobId && c.IsActive)
                .OrderBy(c => c.DisplayOrder)
                .Select(c => new
                {
                    id = c.CriterionID,
                    name = c.Name,
                    weight = c.Weight,
                    criterionType = c.CriterionType,
                    criterionGroupId = c.CriterionGroupId,
                    priorityLevel = c.PriorityLevel,
                    @operator = c.Operator,
                    targetValue = c.TargetValue,
                    minDurationMonths = c.MinDurationMonths,
                    evidenceSources = c.EvidenceSources,
                    evaluationGuidance = c.EvaluationGuidance,
                    displayOrder = c.DisplayOrder,
                    isActive = c.IsActive
                })
                .ToListAsync();

            var applicationCount = await _context.Applications.CountAsync(a => a.JobID == jobId);
            double applyRate = jobInfo.viewCount > 0 ? Math.Round(((double)applicationCount / jobInfo.viewCount) * 100, 1) : 0;
            int interestedCount = (int)Math.Round(jobInfo.viewCount * 0.12);

            return new
            {
                jobInfo = new
                {
                    jobInfo.id,
                    jobInfo.title,
                    jobInfo.rawTitle,
                    jobInfo.description,
                    jobInfo.requirements,
                    jobInfo.salaryRange,
                    jobInfo.createdAt,
                    jobInfo.deadline,
                    jobInfo.startDate,
                    jobInfo.maxCandidates,
                    jobInfo.status,
                    jobInfo.rejectReason,
                    jobInfo.isApproved,
                    jobInfo.isExpired,
                    jobInfo.isRecruiting,
                    jobInfo.lifecycleStatus,
                    jobInfo.repostedFromJobId,
                    jobInfo.campaignGroupId,
                    jobInfo.recruitmentRound,
                    jobInfo.position,
                    jobInfo.branch,
                    jobInfo.category,
                    jobInfo.jobLevel,
                    viewCount = jobInfo.viewCount,
                    criteria = criteria
                },
                wordsToHighlight = new List<string>(),
                stats = new
                {
                    applicationsCount = applicationCount,
                    viewsCount = jobInfo.viewCount,
                    interestedCount = interestedCount,
                    applyRate = applyRate
                }
            };
        }

        public async Task<bool> ApproveJobAndSyncAiAsync(string jobId)
        {
            var job = await _context.JobPostings.FindAsync(jobId);
            if (job == null || job.Status != "Pending") return false;

            if (job.Deadline.Date < JobLifecyclePolicy.TodayVietnam) return false;

            job.Status = "Published";
            job.ApprovedAt = DateTime.Now;
            await _context.SaveChangesAsync();

            // Trigger notification to Recruiter
            try
            {
                var recruiter = await _context.Recruiters.FindAsync(job.RecruiterID);
                if (recruiter != null)
                {
                    string positionName = "Chưa cập nhật";
                    var position = await _context.Positions.FindAsync(job.PositionID);
                    if (position != null) positionName = position.PositionName;

                    await _notificationService.CreateNotificationAsync(
                        recruiter.AccountID,
                        $"Đã duyệt tin: {positionName}",
                        $"Tin {positionName}, đợt {job.RecruitmentRound} đã được quản trị viên phê duyệt và đang hiển thị công khai.",
                        $"/recruiter/jobs/{job.JobID}"
                    );
                }
            }
            catch (Exception ex)
            {
                _logger.LogError("Lỗi gửi thông báo duyệt tin tuyển dụng cho HR: " + ex.Message);
            }

            return true;
        }

        public async Task<bool> RejectJobAsync(string jobId, string reason)
        {
            var job = await _context.JobPostings.FindAsync(jobId);
            if (job == null || job.Status != "Pending") return false;

            job.Status = "Rejected";
            job.RejectReason = reason ?? "";
            await _context.SaveChangesAsync();

            // Trigger notification to Recruiter kèm lý do cụ thể
            try
            {
                var recruiter = await _context.Recruiters.FindAsync(job.RecruiterID);
                if (recruiter != null)
                {
                    string positionName = "Chưa cập nhật";
                    var position = await _context.Positions.FindAsync(job.PositionID);
                    if (position != null) positionName = position.PositionName;

                    await _notificationService.CreateNotificationAsync(
                        recruiter.AccountID,
                        $"Tin bị từ chối: {positionName}",
                        $"Tin {positionName}, đợt {job.RecruitmentRound} chưa được phê duyệt. Lý do: {job.RejectReason}",
                        $"/recruiter/jobs/{job.JobID}"
                    );
                }
            }
            catch (Exception ex)
            {
                _logger.LogError("Lỗi gửi thông báo từ chối tin tuyển dụng cho HR: " + ex.Message);
            }

            return true;
        }

        public async Task<bool> FlagJobAsync(string jobId, string reason)
        {
            var job = await _context.JobPostings.FindAsync(jobId);
            if (job == null) return false;

            job.Status = "Flagged";
            job.RejectReason = reason ?? "Cần kiểm duyệt nội dung";
            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<bool> UnflagJobAsync(string jobId)
        {
            var job = await _context.JobPostings.FindAsync(jobId);
            if (job == null || job.Status != "Flagged") return false;

            job.Status = "Published";
            job.RejectReason = "";
            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<(int successCount, int failCount)> BulkApproveJobsAsync(List<string> jobIds)
        {
            int successCount = 0;
            int failCount = 0;

            foreach (var jobId in jobIds)
            {
                try
                {
                    var ok = await ApproveJobAndSyncAiAsync(jobId);
                    if (ok) successCount++;
                    else failCount++;
                }
                catch (Exception ex)
                {
                    _logger.LogError($"Lỗi khi duyệt hàng loạt tin {jobId}: " + ex.Message);
                    failCount++;
                }
            }

            return (successCount, failCount);
        }

        public async Task<IEnumerable<object>> GetAllJobsAsync()
        {
            DateTime today = JobLifecyclePolicy.TodayVietnam;
            return await (from j in _context.JobPostings
                          join p in _context.Positions on j.PositionID equals p.PositionID into pj
                          from p in pj.DefaultIfEmpty()
                          join b in _context.Branches on j.BranchID equals b.BranchID into bj
                          from b in bj.DefaultIfEmpty()
                          where j.Status == "Published"
                                && (!j.StartDate.HasValue || j.StartDate.Value.Date <= today)
                                && j.Deadline.Date >= today
                          orderby j.CreatedAt descending
                          select new {
                              id = j.JobID,
                              description = j.JobDescription,
                              requirements = j.JobRequirement,
                              salaryRange = (j.SalaryMin == 0 && j.SalaryMax == 0) ? "Thỏa thuận" : (j.SalaryMax == 0 ? j.SalaryMin + " triệu" : j.SalaryMin + " - " + j.SalaryMax + " triệu"),
                              createdAt = j.CreatedAt,
                              deadline = j.Deadline,
                              startDate = j.StartDate,
                              maxCandidates = j.MaxCandidates,
                              position = p != null ? new { id = p.PositionID, name = p.PositionName } : null,
                              branch = b != null ? new { id = b.BranchID, name = b.BranchName } : null
                          }).ToListAsync();
        }

        public async Task<IEnumerable<object>> GetPendingJobsAsync()
        {
            return await (from j in _context.JobPostings
                          join p in _context.Positions on j.PositionID equals p.PositionID into pj
                          from p in pj.DefaultIfEmpty()
                          join b in _context.Branches on j.BranchID equals b.BranchID into bj
                          from b in bj.DefaultIfEmpty()
                          where j.Status == "Pending"
                          orderby j.CreatedAt descending
                          select new {
                              id = j.JobID,
                              salaryRange = (j.SalaryMin == 0 && j.SalaryMax == 0) ? "Thỏa thuận" : (j.SalaryMax == 0 ? j.SalaryMin + " triệu" : j.SalaryMin + " - " + j.SalaryMax + " triệu"),
                              createdAt = j.CreatedAt,
                              deadline = j.Deadline,
                              position = p != null ? new { id = p.PositionID, name = p.PositionName } : null,
                              branch = b != null ? new { id = b.BranchID, name = b.BranchName } : null
                          }).ToListAsync();
        }

    }
}
