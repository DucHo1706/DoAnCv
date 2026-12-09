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
        private readonly AppDbContext _context;
        private readonly IAiService _aiService;
        private readonly ILogger<JobService> _logger;
        private readonly NotificationService _notificationService;

        public JobService(
            AppDbContext context, 
            IAiService aiService, 
            ILogger<JobService> logger,
            NotificationService notificationService)
        {
            _context = context;
            _aiService = aiService;
            _logger = logger;
            _notificationService = notificationService;
        }

        public async Task<string> CreatePendingJobAsync(CreateJobRequest request, string accountId)
        {
            var recruiter = await RecruiterProfileHelper.EnsureRecruiterAsync(_context, accountId);
            if (recruiter == null) throw new Exception("Không tìm thấy thông tin Nhà tuyển dụng hợp lệ!");

            var position = await _context.Positions.FindAsync(request.PositionId);
            if (position == null) throw new Exception("Vị trí không tồn tại");

            var recruitmentDates = NormalizeRecruitmentDates(request.StartDate, request.Deadline);
            
            decimal minSal = 0, maxSal = 0;
            if (!string.IsNullOrWhiteSpace(request.SalaryRange))
            {
                
                var cleanText = request.SalaryRange.Replace(",", "").Replace(".", "");
                
                var matches = System.Text.RegularExpressions.Regex.Matches(cleanText, @"\d+");
                
                if (matches.Count >= 2)
                {
                    decimal.TryParse(matches[0].Value, out minSal);
                    decimal.TryParse(matches[1].Value, out maxSal);
                    if (minSal > maxSal) { var temp = minSal; minSal = maxSal; maxSal = temp; }
                }
                else if (matches.Count == 1)
                {
                    decimal.TryParse(matches[0].Value, out minSal);
                }

                if (minSal >= 1000) minSal /= 1000000;
                if (maxSal >= 1000) maxSal /= 1000000;
            }

            string newJobId = Guid.NewGuid().ToString();
            string slugTitle = !string.IsNullOrWhiteSpace(request.Title)
                ? request.Title.Trim()
                : (await _context.Positions.AsNoTracking()
                    .Where(p => p.PositionID == request.PositionId)
                    .Select(p => p.PositionName)
                    .FirstOrDefaultAsync() ?? "viec-lam");

            var newJob = new JobPosting
            {
                JobID = newJobId,
                Title = string.IsNullOrWhiteSpace(request.Title) ? null : request.Title.Trim(),
                Slug = RecruitmentBackend.Utilities.SlugHelper.GenerateJobSlug(slugTitle, newJobId),
                PositionID = request.PositionId,
                BranchID = request.BranchId,
                CategoryID = request.CategoryId,
                JobLevelID = request.JobLevelId,
                RecruiterID = recruiter.RecruiterID,
                JobDescription = request.Description,
                JobRequirement = request.Requirements,
                SalaryMin = minSal, 
                SalaryMax = maxSal,
                StartDate = recruitmentDates.StartDate,
                MaxCandidates = request.MaxCandidates,
                Deadline = recruitmentDates.Deadline,
                Status = request.SaveAsDraft ? "Draft" : "Pending",
                RejectReason = "",
                ApprovedBy = null,
                JDExtractedSkills = "[]"
            };

            // Kiểm tra danh sách tiêu chí
            if (request.Criteria == null || !request.Criteria.Any())
            {
                throw new Exception("Vui lòng thêm ít nhất 1 tiêu chí đánh giá CV.");
            }

            var totalWeight = request.Criteria.Sum(c => c.Weight);
            if (totalWeight != 100)
            {
                throw new Exception($"Tổng trọng số tiêu chí phải bằng 100%. Hiện tại đang là {totalWeight}%.");
            }

            if (request.Criteria.Any(c => string.IsNullOrWhiteSpace(c.Name)))
            {
                throw new Exception("Tên tiêu chí đánh giá không được để trống.");
            }

            ValidateStructuredCriteria(request.Criteria);

            _context.JobPostings.Add(newJob);

            var criteriaEntities = request.Criteria
                .Select((criterion, index) => CreateCriterionEntity(criterion, newJob.JobID, index))
                .ToList();

            _context.JobCriteria.AddRange(criteriaEntities);
            await _context.SaveChangesAsync();

            // Trigger notification to Admins (skip for Draft)
            if (!request.SaveAsDraft)
            {
                try
                {
                    string displayJobTitle = !string.IsNullOrWhiteSpace(newJob.Title) ? newJob.Title : position.PositionName;
                    var admins = await _context.Accounts.Where(a => a.RoleEntity != null && a.RoleEntity.Name == "Admin").ToListAsync();
                    foreach (var admin in admins)
                    {
                        await _notificationService.CreateNotificationAsync(
                            admin.AccountID,
                            $"Tin chờ duyệt: {displayJobTitle}",
                            $"HR {recruiter.FullName} vừa gửi tin {displayJobTitle}, đợt {newJob.RecruitmentRound}; hạn nhận hồ sơ {newJob.Deadline:dd/MM/yyyy}.",
                            $"/admin/jobs/{newJob.JobID}"
                        );
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError("Lỗi gửi thông báo tuyển dụng cho Admin: " + ex.Message);
                }
            }

            return newJob.JobID;
        }

        public async Task<(bool Success, string Message, string? JobId, int? RecruitmentRound)> RepostJobAsync(
            string sourceJobId,
            RepostJobRequest request,
            string accountId)
        {
            if (request == null)
            {
                return (false, "Dữ liệu đăng lại tin tuyển dụng không hợp lệ.", null, null);
            }

            var recruiter = await RecruiterProfileHelper.EnsureRecruiterAsync(_context, accountId);
            if (recruiter == null)
            {
                return (false, "Không tìm thấy thông tin HR.", null, null);
            }

            var sourceJob = await _context.JobPostings
                .Include(job => job.Criteria)
                .FirstOrDefaultAsync(job => job.JobID == sourceJobId);
            if (sourceJob == null)
            {
                return (false, "Không tìm thấy tin tuyển dụng cần đăng lại.", null, null);
            }

            bool isAssignedToBranch = await _context.RecruiterBranches.AnyAsync(item =>
                item.RecruiterID == recruiter.RecruiterID && item.BranchID == sourceJob.BranchID);
            if (sourceJob.RecruiterID != recruiter.RecruiterID && !isAssignedToBranch)
            {
                return (false, "Bạn không có quyền đăng lại tin tuyển dụng này.", null, null);
            }

            if (!JobLifecyclePolicy.IsExpired(sourceJob))
            {
                return (false, "Chỉ có thể đăng lại tin đã hết hạn. Tin đang tuyển có thể được quản lý bằng chức năng tạm ẩn.", null, null);
            }

            if (request.Criteria == null || request.Criteria.Count == 0 || request.Criteria.Sum(item => item.Weight) != 100)
            {
                return (false, "Tin đăng lại phải có ít nhất một tiêu chí và tổng trọng số phải bằng 100%.", null, null);
            }

            try
            {
                ValidateStructuredCriteria(request.Criteria);
            }
            catch (Exception exception)
            {
                return (false, exception.Message, null, null);
            }

            bool positionExists = await _context.Positions.AnyAsync(item => item.PositionID == request.PositionId);
            bool branchExists = await _context.Branches.AnyAsync(item => item.BranchID == request.BranchId);
            if (!positionExists || !branchExists)
            {
                return (false, "Vị trí hoặc chi nhánh của đợt tuyển dụng mới không hợp lệ.", null, null);
            }

            (DateTime? startDate, DateTime deadline) recruitmentDates;
            try
            {
                recruitmentDates = NormalizeRecruitmentDates(request.StartDate, request.Deadline);
            }
            catch (Exception exception)
            {
                return (false, exception.Message, null, null);
            }

            string campaignGroupId = string.IsNullOrWhiteSpace(sourceJob.CampaignGroupID)
                ? sourceJob.JobID
                : sourceJob.CampaignGroupID;
            if (string.IsNullOrWhiteSpace(sourceJob.CampaignGroupID))
            {
                sourceJob.CampaignGroupID = campaignGroupId;
            }
            int maxExistingRound = await _context.JobPostings
                .Where(job => job.CampaignGroupID == campaignGroupId)
                .Select(job => (int?)job.RecruitmentRound)
                .MaxAsync() ?? 1;
            int newRound = Math.Max(sourceJob.RecruitmentRound, maxExistingRound) + 1;

            decimal minSalary = 0;
            decimal maxSalary = 0;
            string salaryText = (request.SalaryRange ?? string.Empty).Replace(",", string.Empty).Replace(".", string.Empty);
            var salaryMatches = System.Text.RegularExpressions.Regex.Matches(salaryText, @"\d+");
            if (salaryMatches.Count >= 2)
            {
                decimal.TryParse(salaryMatches[0].Value, out minSalary);
                decimal.TryParse(salaryMatches[1].Value, out maxSalary);
                if (minSalary > maxSalary) (minSalary, maxSalary) = (maxSalary, minSalary);
            }
            else if (salaryMatches.Count == 1)
            {
                decimal.TryParse(salaryMatches[0].Value, out minSalary);
            }
            if (minSalary >= 1000) minSalary /= 1000000;
            if (maxSalary >= 1000) maxSalary /= 1000000;

            var repostedJob = new JobPosting
            {
                JobID = Guid.NewGuid().ToString(),
                RecruiterID = recruiter.RecruiterID,
                PositionID = request.PositionId,
                BranchID = request.BranchId,
                CategoryID = request.CategoryId,
                JobLevelID = request.JobLevelId,
                StartDate = recruitmentDates.startDate,
                Deadline = recruitmentDates.deadline,
                MaxCandidates = request.MaxCandidates,
                SalaryMin = minSalary,
                SalaryMax = maxSalary,
                JobDescription = request.Description.Trim(),
                JobRequirement = request.Requirements.Trim(),
                JDExtractedSkills = "[]",
                Status = "Pending",
                RejectReason = string.Empty,
                ApprovedBy = null,
                ApprovedAt = null,
                CreatedAt = VietnamTimeService.NowLocal,
                ViewCount = 0,
                RepostedFromJobID = sourceJob.JobID,
                CampaignGroupID = campaignGroupId,
                RecruitmentRound = newRound
            };

            _context.JobPostings.Add(repostedJob);
            _context.JobCriteria.AddRange(request.Criteria.Select((criterion, index) =>
                CreateCriterionEntity(criterion, repostedJob.JobID, index)));

            await _context.SaveChangesAsync();

            try
            {
                string positionName = await _context.Positions
                    .Where(position => position.PositionID == repostedJob.PositionID)
                    .Select(position => position.PositionName)
                    .FirstOrDefaultAsync() ?? "Chưa cập nhật vị trí";
                var adminIds = await _context.Accounts
                    .Where(account => account.RoleEntity != null && account.RoleEntity.Name == "Admin")
                    .Select(account => account.AccountID)
                    .ToListAsync();
                foreach (string adminId in adminIds)
                {
                    await _notificationService.CreateNotificationAsync(
                        adminId,
                        $"Tin đăng lại chờ duyệt: {positionName}",
                        $"HR {recruiter.FullName} vừa gửi đợt {newRound} của tin {positionName}; hạn nhận hồ sơ {repostedJob.Deadline:dd/MM/yyyy}.",
                        $"/admin/jobs/{repostedJob.JobID}");
                }
            }
            catch (Exception exception)
            {
                _logger.LogWarning(exception, "Không gửi được thông báo Admin cho tin đăng lại {JobId}.", repostedJob.JobID);
            }

            return (
                true,
                $"Đã tạo đợt tuyển dụng {newRound} và gửi quản trị viên duyệt. Hồ sơ của đợt cũ được giữ riêng.",
                repostedJob.JobID,
                newRound);
        }

        public async Task<(bool Success, string Message)> UpdateRecruiterJobAsync(string jobId, CreateJobRequest request, string accountId)
        {
            var recruiter = await RecruiterProfileHelper.EnsureRecruiterAsync(_context, accountId);
            if (recruiter == null) return (false, "Không tìm thấy thông tin HR.");

            var job = await _context.JobPostings.Include(j => j.Criteria).FirstOrDefaultAsync(j => j.JobID == jobId);
            if (job == null) return (false, "Không tìm thấy tin tuyển dụng.");

            var isAssignedToBranch = await _context.RecruiterBranches.AnyAsync(rb =>
                rb.RecruiterID == recruiter.RecruiterID && rb.BranchID == job.BranchID);
            if (job.RecruiterID != recruiter.RecruiterID && !isAssignedToBranch)
                return (false, "Bạn không có quyền chỉnh sửa tin tuyển dụng này.");

            if (job.Status == "Archived" || job.Status == "Flagged")
                return (false, "Tin đang được lưu trữ hoặc kiểm duyệt nên chưa thể chỉnh sửa.");

            if (JobLifecyclePolicy.IsExpired(job))
                return (false, "Tin đã hết hạn và được giữ làm lịch sử. Vui lòng dùng chức năng ÄÄƒng lại để tạo đợt tuyển dụng mới.");

            if (request.Criteria == null || request.Criteria.Count == 0 || request.Criteria.Sum(c => c.Weight) != 100)
                return (false, "Tin phải có ít nhất một tiêu chí và tổng trọng số phải bằng 100%.");

            try
            {
                ValidateStructuredCriteria(request.Criteria);
            }
            catch (Exception exception)
            {
                return (false, exception.Message);
            }

            var positionExists = await _context.Positions.AnyAsync(p => p.PositionID == request.PositionId);
            var branchExists = await _context.Branches.AnyAsync(b => b.BranchID == request.BranchId);
            if (!positionExists || !branchExists) return (false, "Vị trí hoặc chi nhánh không hợp lệ.");

            var applicationCount = await _context.Applications.CountAsync(a => a.JobID == jobId);
            var changesScoringContext = job.PositionID != request.PositionId
                || job.CategoryID != request.CategoryId
                || job.JobLevelID != request.JobLevelId
                || job.JobDescription != request.Description
                || job.JobRequirement != request.Requirements
                || job.Criteria.Count != request.Criteria.Count
                || job.Criteria.OrderBy(c => c.DisplayOrder).Select(BuildCriterionSignature)
                    .SequenceEqual(request.Criteria.Select(BuildCriterionSignature)) == false;

            if (applicationCount > 0 && changesScoringContext)
                return (false, "Tin đã có ứng viên. Không thể thay đổi vị trí, mô tả, yêu cầu hoặc tiêu chí vì sẽ làm sai lệch kết quả AI hiện có.");

            decimal minSal = 0, maxSal = 0;
            var cleanText = (request.SalaryRange ?? "").Replace(",", "").Replace(".", "");
            var matches = System.Text.RegularExpressions.Regex.Matches(cleanText, @"\d+");
            if (matches.Count >= 2)
            {
                decimal.TryParse(matches[0].Value, out minSal);
                decimal.TryParse(matches[1].Value, out maxSal);
                if (minSal > maxSal) (minSal, maxSal) = (maxSal, minSal);
            }
            else if (matches.Count == 1) decimal.TryParse(matches[0].Value, out minSal);
            if (minSal >= 1000) minSal /= 1000000;
            if (maxSal >= 1000) maxSal /= 1000000;

            job.Title = string.IsNullOrWhiteSpace(request.Title) ? null : request.Title.Trim();
            job.PositionID = request.PositionId;
            job.BranchID = request.BranchId;
            job.CategoryID = request.CategoryId;
            job.JobLevelID = request.JobLevelId;
            job.JobDescription = request.Description.Trim();
            job.JobRequirement = request.Requirements.Trim();
            job.SalaryMin = minSal;
            job.SalaryMax = maxSal;
            (DateTime? StartDate, DateTime Deadline) recruitmentDates;
            try
            {
                recruitmentDates = NormalizeRecruitmentDates(request.StartDate, request.Deadline ?? job.Deadline);
            }
            catch (Exception exception)
            {
                return (false, exception.Message);
            }

            job.StartDate = recruitmentDates.StartDate;
            job.Deadline = recruitmentDates.Deadline;
            job.MaxCandidates = request.MaxCandidates;
            job.RejectReason = "";

            if (applicationCount == 0)
            {
                _context.JobCriteria.RemoveRange(job.Criteria);
                _context.JobCriteria.AddRange(request.Criteria.Select((criterion, index) =>
                    CreateCriterionEntity(criterion, job.JobID, index)));
            }

            // Mọi thay đổi trước khi có ứng viên đều phải được Admin duyệt lại (trừ khi HR chủ động lưu Nháp).
            if (applicationCount == 0)
            {
                job.Status = request.SaveAsDraft ? "Draft" : "Pending";
            }
            await _context.SaveChangesAsync();
            return (true, applicationCount == 0
                ? (request.SaveAsDraft
                    ? "Đã lưu bản nháp tin tuyển dụng."
                    : "Đã cập nhật và gửi lại tin để Admin duyệt.")
                : "Đã cập nhật các thông tin vận hành của tin tuyển dụng.");
        }

        public async Task<(bool Success, string Message)> ArchiveJobAsync(string jobId, string accountId, bool isAdmin)
        {
            var job = await _context.JobPostings.FindAsync(jobId);
            if (job == null) return (false, "Không tìm thấy tin tuyển dụng.");
            if (!isAdmin)
            {
                var recruiter = await RecruiterProfileHelper.EnsureRecruiterAsync(_context, accountId);
                if (recruiter == null) return (false, "Không tìm thấy thông tin HR.");
                var assigned = await _context.RecruiterBranches.AnyAsync(rb => rb.RecruiterID == recruiter.RecruiterID && rb.BranchID == job.BranchID);
                if (job.RecruiterID != recruiter.RecruiterID && !assigned) return (false, "Bạn không có quyền lưu trữ tin này.");
            }
            if (job.Status == "Archived") return (false, "Tin đã được lưu trữ trước đó.");
            job.Status = "Archived";
            await _context.SaveChangesAsync();
            return (true, "Đã lưu trữ tin tuyển dụng. Dữ liệu ứng viên và kết quả AI vẫn được giữ nguyên.");
        }

        public async Task<(bool Success, string Message)> RestoreArchivedJobAsync(string jobId, string accountId, bool isAdmin)
        {
            var job = await _context.JobPostings.FindAsync(jobId);
            if (job == null || job.Status != "Archived") return (false, "Không tìm thấy tin đang lưu trữ.");
            if (!isAdmin)
            {
                var recruiter = await RecruiterProfileHelper.EnsureRecruiterAsync(_context, accountId);
                if (recruiter == null) return (false, "Không tìm thấy thông tin HR.");
                var assigned = await _context.RecruiterBranches.AnyAsync(rb => rb.RecruiterID == recruiter.RecruiterID && rb.BranchID == job.BranchID);
                if (job.RecruiterID != recruiter.RecruiterID && !assigned) return (false, "Bạn không có quyền khôi phục tin này.");
            }
            job.Status = "Pending";
            job.RejectReason = "";
            await _context.SaveChangesAsync();
            return (true, "Đã khôi phục và chuyển tin về trạng thái chờ duyệt.");
        }

        public async Task<(bool Success, string Message, string? JobId)> CloneJobAsync(string sourceJobId, string accountId)
        {
            var recruiter = await RecruiterProfileHelper.EnsureRecruiterAsync(_context, accountId);
            if (recruiter == null)
            {
                return (false, "Không tìm thấy thông tin HR.", null);
            }

            var sourceJob = await _context.JobPostings
                .Include(job => job.Criteria)
                .FirstOrDefaultAsync(job => job.JobID == sourceJobId);
            if (sourceJob == null)
            {
                return (false, "Không tìm thấy tin tuyển dụng cần nhân bản.", null);
            }

            bool isAssignedToBranch = !string.IsNullOrWhiteSpace(sourceJob.BranchID) && await _context.RecruiterBranches.AnyAsync(item =>
                item.RecruiterID == recruiter.RecruiterID && item.BranchID == sourceJob.BranchID);
            if (sourceJob.RecruiterID != recruiter.RecruiterID && !string.IsNullOrEmpty(sourceJob.RecruiterID) && !isAssignedToBranch)
            {
                return (false, "Bạn không có quyền nhân bản tin tuyển dụng này.", null);
            }

            DateTime today = JobLifecyclePolicy.TodayVietnam;
            var clonedJob = new JobPosting
            {
                JobID = Guid.NewGuid().ToString(),
                Title = string.IsNullOrWhiteSpace(sourceJob.Title) ? null : $"{sourceJob.Title} (Bản sao)",
                RecruiterID = recruiter.RecruiterID,
                PositionID = sourceJob.PositionID,
                BranchID = sourceJob.BranchID,
                CategoryID = sourceJob.CategoryID,
                JobLevelID = sourceJob.JobLevelID,
                StartDate = today,
                Deadline = today.AddDays(30),
                MaxCandidates = sourceJob.MaxCandidates,
                SalaryMin = sourceJob.SalaryMin,
                SalaryMax = sourceJob.SalaryMax,
                JobDescription = sourceJob.JobDescription,
                JobRequirement = sourceJob.JobRequirement,
                JDExtractedSkills = sourceJob.JDExtractedSkills ?? "[]",
                Status = "Pending",
                RejectReason = string.Empty,
                ApprovedBy = null,
                ApprovedAt = null,
                CreatedAt = VietnamTimeService.NowLocal,
                ViewCount = 0,
                RepostedFromJobID = sourceJob.JobID,
                CampaignGroupID = null,
                RecruitmentRound = 1
            };

            _context.JobPostings.Add(clonedJob);

            var activeCriteria = (sourceJob.Criteria ?? new List<JobCriterion>())
                .Where(c => c.IsActive)
                .OrderBy(c => c.DisplayOrder)
                .ToList();

            if (activeCriteria.Count > 0)
            {
                var clonedCriteria = activeCriteria.Select((c, idx) => new JobCriterion
                {
                    CriterionID = Guid.NewGuid().ToString(),
                    JobID = clonedJob.JobID,
                    Name = c.Name,
                    Weight = c.Weight,
                    CriterionGroupId = c.CriterionGroupId,
                    CriterionType = c.CriterionType,
                    PriorityLevel = c.PriorityLevel,
                    Operator = c.Operator,
                    TargetValue = c.TargetValue,
                    MinDurationMonths = c.MinDurationMonths,
                    EvidenceSources = c.EvidenceSources,
                    EvaluationGuidance = c.EvaluationGuidance,
                    DisplayOrder = idx,
                    IsActive = true
                }).ToList();

                _context.JobCriteria.AddRange(clonedCriteria);
            }

            await _context.SaveChangesAsync();

            try
            {
                string positionName = await _context.Positions
                    .Where(position => position.PositionID == clonedJob.PositionID)
                    .Select(position => position.PositionName)
                    .FirstOrDefaultAsync() ?? "Chưa cập nhật vị trí";
                var adminIds = await _context.Accounts
                    .Where(account => account.RoleEntity != null && account.RoleEntity.Name == "Admin")
                    .Select(account => account.AccountID)
                    .ToListAsync();
                foreach (string adminId in adminIds)
                {
                    await _notificationService.CreateNotificationAsync(
                        adminId,
                        $"Tin nhân bản chờ duyệt: {positionName}",
                        $"HR {recruiter.FullName} vừa nhân bản tin {positionName}; hạn nhận hồ sơ {clonedJob.Deadline:dd/MM/yyyy}.",
                        $"/admin/jobs/{clonedJob.JobID}");
                }
            }
            catch (Exception exception)
            {
                _logger.LogWarning(exception, "Không gửi được thông báo Admin cho tin nhân bản {JobId}.", clonedJob.JobID);
            }

            return (true, "Đã nhân bản tin tuyển dụng thành công và gửi chờ Admin duyệt.", clonedJob.JobID);
        }

        public async Task<(bool Success, string Message)> DeleteRecruiterJobAsync(string jobId, string accountId, bool isAdmin)
        {
            var job = await _context.JobPostings
                .Include(j => j.Criteria)
                .FirstOrDefaultAsync(j => j.JobID == jobId);
            if (job == null) return (false, "Không tìm thấy tin tuyển dụng.");

            if (!isAdmin)
            {
                var recruiter = await RecruiterProfileHelper.EnsureRecruiterAsync(_context, accountId);
                if (recruiter == null) return (false, "Không tìm thấy thông tin HR.");
                var assigned = await _context.RecruiterBranches.AnyAsync(rb => rb.RecruiterID == recruiter.RecruiterID && rb.BranchID == job.BranchID);
                if (job.RecruiterID != recruiter.RecruiterID && !assigned)
                    return (false, "Bạn không có quyền xóa tin tuyển dụng này.");
            }

            bool hasApplications = await _context.Applications.AnyAsync(a => a.JobID == jobId);
            if (hasApplications)
                return (false, "Tin đã có hồ sơ ứng tuyển nên không thể xóa. Vui lòng dùng chức năng Lưu trữ hoặc Tạm ẩn.");

            if (job.Status != "Draft" && job.Status != "Pending" && job.Status != "Rejected")
                return (false, "Chỉ có thể xóa tin ở trạng thái Nháp, Chờ duyệt hoặc Bị từ chối và chưa có ứng viên.");

            _context.JobCriteria.RemoveRange(job.Criteria);
            _context.JobPostings.Remove(job);
            await _context.SaveChangesAsync();
            return (true, "Đã xóa tin tuyển dụng thành công.");
        }

    }
}
