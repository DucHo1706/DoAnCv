using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using RecruitmentBackend.Data;
using RecruitmentBackend.DTOs.Requests;
using RecruitmentBackend.DTOs.Responses;
using RecruitmentBackend.Interfaces;
using RecruitmentBackend.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Text.Json;
using System.Threading.Tasks;

namespace RecruitmentBackend.Services
{
    public partial class CandidateComparisonService
    {
        private readonly AppDbContext _context;
        private readonly ILogger<CandidateComparisonService> _logger;

        public CandidateComparisonService(
            AppDbContext context,
            ILogger<CandidateComparisonService> logger
        )
        {
            _context = context;
            _logger = logger;
        }

        public async Task<(bool IsSuccess, string Message, object Data)> GetCandidateRankingsAsync(
            string jobId,
            string? sortBy,
            string? criterionName,
            string? search,
            string? skill,
            decimal? minScore,
            double? minYearsOfExperience,
            ClaimsPrincipal user
        )
        {
            if (string.IsNullOrWhiteSpace(jobId) == true)
            {
                return (false, "JobId không được để trống.", null);
            }

            string normalizedJobId = jobId.Trim();

            var ownershipResult = await GetOwnedJobAsync(normalizedJobId, user);
            if (ownershipResult.IsSuccess == false)
            {
                return (false, ownershipResult.Message, null);
            }

            string normalizedSortBy = "overall";
            if (string.IsNullOrWhiteSpace(sortBy) == false)
            {
                normalizedSortBy = sortBy.Trim().ToLowerInvariant();
            }

            if (normalizedSortBy != "overall" && normalizedSortBy != "criterion")
            {
                return (false, "sortBy chỉ nhận giá trị overall hoặc criterion.", null);
            }

            if (normalizedSortBy == "criterion" && string.IsNullOrWhiteSpace(criterionName) == true)
            {
                return (false, "Vui lòng cung cấp criterionName khi xếp hạng theo tiêu chí.", null);
            }

            if (minScore is < 0 or > 100)
            {
                return (false, "Điểm AI tối thiểu phải từ 0 đến 100.", null);
            }

            if (minYearsOfExperience is < 0 or > 80)
            {
                return (false, "Số năm kinh nghiệm tối thiểu phải từ 0 đến 80.", null);
            }

            var job = ownershipResult.Job!;
            var rawCandidates = await GetRawCandidatesAsync(job.JobID, null);
            var response = await BuildResponseAsync(job, rawCandidates);

            string normalizedSearch = string.Empty;
            if (string.IsNullOrWhiteSpace(search) == false)
            {
                normalizedSearch = search.Trim();
                response.Candidates = response.Candidates
                    .Where(candidate =>
                        candidate.CandidateName.Contains(normalizedSearch, StringComparison.OrdinalIgnoreCase) ||
                        candidate.CandidateEmail.Contains(normalizedSearch, StringComparison.OrdinalIgnoreCase) ||
                        candidate.CandidatePhone.Contains(normalizedSearch, StringComparison.OrdinalIgnoreCase) ||
                        candidate.Degree.Contains(normalizedSearch, StringComparison.OrdinalIgnoreCase) ||
                        candidate.Major.Contains(normalizedSearch, StringComparison.OrdinalIgnoreCase) ||
                        candidate.University.Contains(normalizedSearch, StringComparison.OrdinalIgnoreCase) ||
                        candidate.MatchedSkills.Any(value => value.Contains(normalizedSearch, StringComparison.OrdinalIgnoreCase)))
                    .ToList();
            }

            if (string.IsNullOrWhiteSpace(skill) == false)
            {
                string normalizedSkill = skill.Trim();
                response.Candidates = response.Candidates
                    .Where(candidate => candidate.MatchedSkills.Any(value =>
                        value.Contains(normalizedSkill, StringComparison.OrdinalIgnoreCase)))
                    .ToList();
            }

            if (minScore.HasValue)
            {
                response.Candidates = response.Candidates
                    .Where(candidate => candidate.AiScore.HasValue && candidate.AiScore.Value >= minScore.Value)
                    .ToList();
            }

            if (minYearsOfExperience.HasValue)
            {
                response.Candidates = response.Candidates
                    .Where(candidate => candidate.YearsOfExperience.HasValue &&
                        candidate.YearsOfExperience.Value >= minYearsOfExperience.Value)
                    .ToList();
            }

            if (normalizedSortBy == "criterion")
            {
                string requestedCriterionName = criterionName!.Trim();
                bool criterionExists = response.AvailableCriteria.Any(criterion =>
                    string.Equals(
                        criterion.CriterionName,
                        requestedCriterionName,
                        StringComparison.OrdinalIgnoreCase
                    )
                );

                if (criterionExists == false)
                {
                    return (false, "Không tìm thấy tiêu chí xếp hạng trong công việc này.", null);
                }

                ApplyCriterionRanking(response.Candidates, requestedCriterionName);
            }
            else
            {
                ApplyOverallRanking(response.Candidates);
            }

            var rankingResponse = new CandidateRankingResponse
            {
                JobId = response.JobId,
                JobTitle = response.JobTitle,
                AvailableCriteria = response.AvailableCriteria,
                Candidates = response.Candidates,
                SortBy = normalizedSortBy,
                Search = normalizedSearch
            };

            if (normalizedSortBy == "criterion")
            {
                rankingResponse.CriterionName = criterionName!.Trim();
            }

            return (true, "Lấy danh sách xếp hạng ứng viên thành công.", rankingResponse);
        }

        public async Task<(bool IsSuccess, string Message, object Data)> CompareCandidatesAsync(
            CompareCandidatesRequest request,
            ClaimsPrincipal user
        )
        {
            if (request == null)
            {
                return (false, "Dữ liệu so sánh không hợp lệ.", null);
            }

            if (string.IsNullOrWhiteSpace(request.JobId) == true)
            {
                return (false, "JobId không được để trống.", null);
            }

            string normalizedJobId = request.JobId.Trim();

            if (request.ApplicationIds == null)
            {
                return (false, "Danh sách applicationIds không được để trống.", null);
            }

            var applicationIds = request.ApplicationIds
                .Where(applicationId => string.IsNullOrWhiteSpace(applicationId) == false)
                .Select(applicationId => applicationId.Trim())
                .ToList();

            if (applicationIds.Count < 2 || applicationIds.Count > 4)
            {
                return (false, "Số lượng applicationIds phải từ 2 đến 4.", null);
            }

            if (applicationIds.Count != request.ApplicationIds.Count)
            {
                return (false, "applicationIds không được chứa ID rỗng.", null);
            }

            int distinctApplicationCount = applicationIds
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Count();

            if (distinctApplicationCount != applicationIds.Count)
            {
                return (false, "applicationIds không được chứa ID trùng nhau.", null);
            }

            var ownershipResult = await GetOwnedJobAsync(normalizedJobId, user);
            if (ownershipResult.IsSuccess == false)
            {
                return (false, ownershipResult.Message, null);
            }

            var existingApplications = await _context.Applications
                .Where(application =>
                    application.JobID == ownershipResult.Job!.JobID &&
                    applicationIds.Contains(application.ApplicationID)
                )
                .Select(application => new
                {
                    application.ApplicationID
                })
                .ToListAsync();

            if (existingApplications.Count != applicationIds.Count)
            {
                return (false, "Không tìm thấy một hoặc nhiều hồ sơ trong công việc đã chọn.", null);
            }

            var rawCandidates = await GetRawCandidatesAsync(
                ownershipResult.Job!.JobID,
                applicationIds
            );

            if (rawCandidates.Count != applicationIds.Count)
            {
                return (false, "Không tìm thấy một hoặc nhiều hồ sơ trong công việc đã chọn.", null);
            }

            var response = await BuildResponseAsync(ownershipResult.Job, rawCandidates);
            ApplyOverallRanking(response.Candidates);

            response.Candidates = response.Candidates
                .OrderBy(candidate => applicationIds.IndexOf(candidate.ApplicationId))
                .ToList();

            return (true, "Lấy dữ liệu so sánh ứng viên thành công.", response);
        }

        private async Task<(bool IsSuccess, string Message, JobPosting? Job)> GetOwnedJobAsync(
            string jobId,
            ClaimsPrincipal user
        )
        {
            if (string.IsNullOrWhiteSpace(jobId) == true)
            {
                return (false, "JobId không được để trống.", null);
            }

            string? accountId = user.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrWhiteSpace(accountId) == true)
            {
                return (false, "Không xác định được tài khoản đang đăng nhập.", null);
            }

            var recruiter = await RecruiterProfileHelper.EnsureRecruiterAsync(_context, accountId);

            if (recruiter == null)
            {
                return (false, "Không tìm thấy thông tin Nhà tuyển dụng.", null);
            }

            var job = await _context.JobPostings
                .Include(jobItem => jobItem.Criteria)
                .FirstOrDefaultAsync(jobItem =>
                    jobItem.JobID == jobId &&
                    jobItem.RecruiterID == recruiter.RecruiterID
                );

            if (job == null)
            {
                return (false, "Không tìm thấy công việc hoặc bạn không có quyền truy cập.", null);
            }

            return (true, string.Empty, job);
        }

        private async Task<List<RawCandidateData>> GetRawCandidatesAsync(
            string jobId,
            List<string>? applicationIds
        )
        {
            var query =
                from application in _context.Applications
                join candidateCv in _context.CandidateCVs
                    on application.CVID equals candidateCv.CVID
                join candidate in _context.Candidates
                    on candidateCv.CandidateID equals candidate.CandidateID
                join account in _context.Accounts
                    on candidate.AccountID equals account.AccountID
                join evaluation in _context.AIEvaluations
                    on application.ApplicationID equals evaluation.ApplicationID into evaluationGroup
                from evaluation in evaluationGroup.DefaultIfEmpty()
                where application.JobID == jobId
                select new RawCandidateData
                {
                    ApplicationId = application.ApplicationID,
                    CandidateId = candidate.CandidateID,
                    CandidateName = candidate.FullName,
                    AccountEmail = account.Email,
                    CandidatePhone = candidate.Phone,
                    ApplicationStatus = application.Status,
                    AppliedAt = application.AppliedAt,
                    CvUrl = candidateCv.FilePath,
                    CvEmail = candidateCv.ExtractedEmail,
                    CvPhone = candidateCv.ExtractedPhone,
                    Degree = candidateCv.Degree,
                    Major = candidateCv.Major,
                    University = candidateCv.University,
                    YearsOfExperience = candidateCv.YearsOfExperience,
                    CertificatesJson = candidateCv.Certificates,
                    Evaluation = evaluation
                };

            if (applicationIds != null)
            {
                query = query.Where(candidate => applicationIds.Contains(candidate.ApplicationId));
            }

            return await query.ToListAsync();
        }

        private async Task<CandidateComparisonResponse> BuildResponseAsync(
            JobPosting job,
            List<RawCandidateData> rawCandidates
        )
        {
            string jobTitle = "Chưa cập nhật";
            var position = await _context.Positions
                .FirstOrDefaultAsync(positionItem => positionItem.PositionID == job.PositionID);

            if (position != null && string.IsNullOrWhiteSpace(position.PositionName) == false)
            {
                jobTitle = position.PositionName;
            }

            var availableCriteria = new List<CandidateCriterionDefinitionDto>();
            foreach (var jobCriterion in job.Criteria)
            {
                AddCriterionDefinition(
                    availableCriteria,
                    jobCriterion.Name,
                    jobCriterion.Weight,
                    jobCriterion.Weight
                );
            }

            var parsedCandidates = new List<ParsedCandidateData>();
            foreach (var rawCandidate in rawCandidates)
            {
                var parsedCandidate = ParseCandidate(rawCandidate, job.JobID, jobTitle);
                parsedCandidates.Add(parsedCandidate);

                foreach (var criterionResult in parsedCandidate.ParsedCriteria)
                {
                    AddCriterionDefinition(
                        availableCriteria,
                        criterionResult.CriterionName,
                        criterionResult.Weight,
                        criterionResult.MaxScore
                    );
                }
            }

            var response = new CandidateComparisonResponse
            {
                JobId = job.JobID,
                JobTitle = jobTitle,
                AvailableCriteria = availableCriteria
            };

            foreach (var parsedCandidate in parsedCandidates)
            {
                foreach (var criterionDefinition in availableCriteria)
                {
                    var parsedCriterion = parsedCandidate.ParsedCriteria.FirstOrDefault(criterion =>
                        string.Equals(
                            criterion.CriterionName,
                            criterionDefinition.CriterionName,
                            StringComparison.OrdinalIgnoreCase
                        )
                    );

                    if (parsedCriterion == null)
                    {
                        parsedCandidate.Candidate.CriteriaResults.Add(new CandidateCriterionResultDto
                        {
                            CriterionName = criterionDefinition.CriterionName,
                            Weight = criterionDefinition.Weight,
                            MaxScore = criterionDefinition.MaxScore,
                            Score = null,
                            Comment = string.Empty,
                            HasData = false
                        });
                    }
                    else
                    {
                        parsedCriterion.CriterionName = criterionDefinition.CriterionName;
                        parsedCriterion.Weight = criterionDefinition.Weight;
                        parsedCandidate.Candidate.CriteriaResults.Add(parsedCriterion);
                    }
                }

                response.Candidates.Add(parsedCandidate.Candidate);
            }

            return response;
        }

    }
}
