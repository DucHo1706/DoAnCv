using Microsoft.EntityFrameworkCore;
using RecruitmentBackend.Constants;
using RecruitmentBackend.Data;
using RecruitmentBackend.DTOs.Requests;
using RecruitmentBackend.DTOs.Responses;
using RecruitmentBackend.Interfaces;
using RecruitmentBackend.Models;
using System.Security.Claims;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;


namespace RecruitmentBackend.Services
{
    public partial class TalentPoolService
    {
        public async Task<(bool IsSuccess, string Message, object Data)> SearchDiscoverableCandidatesAsync(
            CandidateDiscoverySearchRequest request,
            ClaimsPrincipal user)
        {
            if (request == null) return (false, "Bộ lọc tìm ứng viên không hợp lệ.", null);
            if (request.MinYearsOfExperience is < 0 or > 80) return (false, "Số năm kinh nghiệm phải từ 0 đến 80.", null);
            if (request.MinAiScore is < 0 or > 100) return (false, "Điểm AI phải từ 0 đến 100.", null);

            var accountId = user.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            var recruiter = await RecruiterProfileHelper.EnsureRecruiterIdAsync(_context, accountId);
            if (recruiter == null) return (false, "Không tìm thấy thông tin nhà tuyển dụng.", null);

            if (string.IsNullOrWhiteSpace(request.JobId) == false)
            {
                var ownsJob = await _context.JobPostings.AnyAsync(job =>
                    job.JobID == request.JobId && job.RecruiterID == recruiter);
                if (!ownsJob) return (false, "Tin tuyển dụng không thuộc quyền quản lý của bạn.", null);
            }

            var now = DateTime.UtcNow;
            var candidates = await _context.Candidates.AsNoTracking()
                .Where(candidate => candidate.RecruiterDiscoveryEnabled &&
                    (!candidate.RecruiterDiscoveryExpiresAt.HasValue || candidate.RecruiterDiscoveryExpiresAt > now))
                .Select(candidate => new
                {
                    candidate.CandidateID,
                    FullName = candidate.FullName ?? string.Empty,
                    Address = candidate.Address ?? string.Empty,
                    ContactAllowed = candidate.RecruiterContactAllowed,
                    CvAllowed = candidate.RecruiterCvAllowed
                })
                .ToListAsync();
            if (candidates.Count == 0) return (true, "Không có ứng viên nào đang cho phép tìm kiếm.", Array.Empty<CandidateDiscoverySearchResponse>());

            var candidateIds = candidates.Select(item => item.CandidateID).ToList();
            var cvs = await _context.CandidateCVs.AsNoTracking()
                .Where(cv => candidateIds.Contains(cv.CandidateID))
                .OrderByDescending(cv => cv.CreatedAt)
                .Select(cv => new
                {
                    cv.CVID,
                    CandidateID = cv.CandidateID ?? string.Empty,
                    FilePath = cv.FilePath ?? string.Empty,
                    CVExtractedSkills = cv.CVExtractedSkills ?? string.Empty,
                    cv.Major,
                    cv.Degree,
                    cv.YearsOfExperience
                })
                .ToListAsync();
            var latestCvByCandidate = cvs
                .GroupBy(cv => cv.CandidateID)
                .ToDictionary(group => group.Key, group => group.First());

            var evaluations = await (
                from evaluation in _context.AIEvaluations.AsNoTracking()
                join application in _context.Applications.AsNoTracking() on evaluation.ApplicationID equals application.ApplicationID
                join cv in _context.CandidateCVs.AsNoTracking() on application.CVID equals cv.CVID
                where candidateIds.Contains(cv.CandidateID)
                select new { CandidateID = cv.CandidateID ?? string.Empty, evaluation.FitScore }
            ).ToListAsync();
            var scores = evaluations
                .GroupBy(item => item.CandidateID)
                .ToDictionary(group => group.Key, group => group.Max(item => item.FitScore));

            var activePoolIds = (await _context.TalentPoolCandidates.AsNoTracking()
                .Where(item => candidateIds.Contains(item.CandidateID)
                    && item.RecruiterID == recruiter
                    && item.IsActive)
                .Select(item => item.CandidateID)
                .ToListAsync()).ToHashSet();

            var keyword = request.Keyword?.Trim() ?? string.Empty;
            var skill = request.Skill?.Trim() ?? string.Empty;
            var rows = new List<CandidateDiscoverySearchResponse>();
            foreach (var candidate in candidates)
            {
                latestCvByCandidate.TryGetValue(candidate.CandidateID, out var cv);
                var skills = cv == null ? new List<string>() : ExtractSkillNames(cv.CVExtractedSkills);
                var score = scores.TryGetValue(candidate.CandidateID, out var foundScore) ? foundScore : (decimal?)null;
                var searchable = candidate.ContactAllowed
                    ? string.Join(" ", candidate.FullName, candidate.Address, cv?.Major, cv?.Degree, string.Join(" ", skills))
                    : string.Join(" ", GetPublicLocation(candidate.Address), cv?.Major, cv?.Degree, string.Join(" ", skills));
                if (keyword.Length > 0 && searchable.Contains(keyword, StringComparison.OrdinalIgnoreCase) == false) continue;
                if (skill.Length > 0 && skills.Any(item => item.Contains(skill, StringComparison.OrdinalIgnoreCase)) == false) continue;
                if (request.MinYearsOfExperience.HasValue && (cv?.YearsOfExperience ?? 0) < request.MinYearsOfExperience.Value) continue;
                if (request.MinAiScore.HasValue && (!score.HasValue || score.Value < request.MinAiScore.Value)) continue;

                rows.Add(new CandidateDiscoverySearchResponse
                {
                    CandidateId = candidate.CandidateID,
                    DisplayName = candidate.ContactAllowed
                        ? candidate.FullName
                        : $"Ứng viên #{candidate.CandidateID[^6..]}",
                    Major = cv?.Major,
                    Address = candidate.ContactAllowed ? candidate.Address : GetPublicLocation(candidate.Address),
                    YearsOfExperience = cv?.YearsOfExperience,
                    HighestAiScore = score,
                    SkillsJson = SerializeSkills(skills),
                    ContactAllowed = candidate.ContactAllowed,
                    CvAllowed = candidate.CvAllowed,
                    LatestCvUrl = candidate.CvAllowed ? cv?.FilePath : null,
                    AlreadyInTalentPool = activePoolIds.Contains(candidate.CandidateID)
                });
            }

            var ordered = rows
                .OrderByDescending(item => item.HighestAiScore ?? -1)
                .ThenByDescending(item => item.YearsOfExperience ?? -1)
                .ThenBy(item => item.DisplayName)
                .ToList();
            var page = Math.Max(1, request.Page);
            var pageSize = Math.Clamp(request.PageSize, 1, 100);
            return (true, "Tìm ứng viên có bật quyền hiển thị thành công.", new
            {
                total = ordered.Count,
                page,
                pageSize,
                items = ordered.Skip((page - 1) * pageSize).Take(pageSize).ToList()
            });
        }

        public async Task<(bool IsSuccess, string Message, object? Data)> SaveDiscoverableCandidateAsync(
            string candidateId,
            UpdateTalentPoolProfileRequest request,
            ClaimsPrincipal user)
        {
            if (string.IsNullOrWhiteSpace(candidateId))
                return (false, "Mã ứng viên không hợp lệ.", null);

            if (request == null)
                return (false, "Thông tin sourcing không hợp lệ.", null);

            var domains = NormalizeSourcingValues(request.Domains);
            var targetPositions = NormalizeSourcingValues(request.TargetPositions);
            var tags = NormalizeSourcingValues(request.Tags);
            if (domains.Count == 0 && targetPositions.Count == 0)
                return (false, "Vui lòng chọn ít nhất một lĩnh vực hoặc vị trí mục tiêu khi lưu ứng viên.", null);

            var allowedStages = new[] { "Saved", "Reviewed", "ContactPlanned", "Contacted", "Responded", "Interested", "Screening", "Interview", "Archived", "NotSuitable" };
            var allowedPriorities = new[] { "Low", "Normal", "High" };
            var stage = string.IsNullOrWhiteSpace(request.SourcingStage) ? "Saved" : request.SourcingStage.Trim();
            var priority = string.IsNullOrWhiteSpace(request.SourcingPriority) ? "Normal" : request.SourcingPriority.Trim();
            if (!allowedStages.Contains(stage, StringComparer.OrdinalIgnoreCase))
                return (false, "Giai đoạn sourcing không hợp lệ.", null);
            if (!allowedPriorities.Contains(priority, StringComparer.OrdinalIgnoreCase))
                return (false, "Mức ưu tiên sourcing không hợp lệ.", null);

            var accountId = user.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            var recruiterId = await RecruiterProfileHelper.EnsureRecruiterIdAsync(_context, accountId);
            if (recruiterId == null)
                return (false, "Không tìm thấy thông tin nhà tuyển dụng.", null);

            var candidate = await _context.Candidates.AsNoTracking()
                .Where(item => item.CandidateID == candidateId && item.RecruiterDiscoveryEnabled &&
                    (!item.RecruiterDiscoveryExpiresAt.HasValue || item.RecruiterDiscoveryExpiresAt > DateTime.UtcNow))
                .Select(item => new
                {
                    item.CandidateID,
                    item.AccountID,
                    FullName = item.FullName ?? string.Empty,
                    Phone = item.Phone ?? string.Empty,
                    item.RecruiterContactAllowed
                })
                .FirstOrDefaultAsync();
            if (candidate == null)
                return (false, "Hồ sơ không tồn tại hoặc ứng viên đã tắt quyền hiển thị.", null);

            var latestCv = await _context.CandidateCVs.AsNoTracking()
                .Where(item => item.CandidateID == candidateId)
                .OrderByDescending(item => item.CreatedAt)
                .Select(item => new
                {
                    item.CVID,
                    CVExtractedSkills = item.CVExtractedSkills ?? string.Empty
                })
                .FirstOrDefaultAsync();

            var talentPoolCandidate = await _context.TalentPoolCandidates
                .FirstOrDefaultAsync(item =>
                    item.CandidateID == candidateId
                    && item.RecruiterID == recruiterId);
            if (talentPoolCandidate == null)
            {
                talentPoolCandidate = new TalentPoolCandidate
                {
                    CandidateID = candidateId,
                    RecruiterID = recruiterId,
                    HighestAiScore = 0
                };
                await _context.TalentPoolCandidates.AddAsync(talentPoolCandidate);
            }

            var candidateEmail = candidate.RecruiterContactAllowed
                ? await _context.Accounts.AsNoTracking()
                    .Where(item => item.AccountID == candidate.AccountID)
                    .Select(item => item.Email)
                    .FirstOrDefaultAsync()
                : string.Empty;

            var skills = latestCv == null
                ? new List<string>()
                : ExtractSkillNames(latestCv.CVExtractedSkills);
            talentPoolCandidate.LatestCVID = latestCv?.CVID;
            talentPoolCandidate.FullName = candidate.RecruiterContactAllowed ? candidate.FullName : "";
            talentPoolCandidate.Email = candidateEmail ?? string.Empty;
            talentPoolCandidate.Phone = candidate.RecruiterContactAllowed ? candidate.Phone : "";
            talentPoolCandidate.HighlightSkillsJson = SerializeSkills(skills);
            talentPoolCandidate.CurrentAvailabilityStatus = "Sourcing";
            talentPoolCandidate.LastUpdatedAt = DateTime.Now;
            talentPoolCandidate.Source = "RecruiterSaved";
            talentPoolCandidate.IsActive = true;
            talentPoolCandidate.DomainJson = JsonSerializer.Serialize(domains);
            talentPoolCandidate.TargetPositionsJson = JsonSerializer.Serialize(targetPositions);
            talentPoolCandidate.JobLevel = string.IsNullOrWhiteSpace(request.JobLevel) ? null : request.JobLevel.Trim();
            talentPoolCandidate.SourcingPriority = priority;
            talentPoolCandidate.SourcingStage = stage;
            talentPoolCandidate.TagsJson = JsonSerializer.Serialize(tags);
            talentPoolCandidate.ExpectedSalary = request.ExpectedSalary;
            talentPoolCandidate.AvailableFrom = request.AvailableFrom;

            await _context.TalentPoolInteractions.AddAsync(new TalentPoolInteraction
            {
                TalentPoolCandidateID = talentPoolCandidate.TalentPoolCandidateID,
                Type = "Sourced",
                Title = "HR lưu ứng viên từ tìm kiếm",
                Content = "Ứng viên được HR lưu từ nguồn tìm kiếm chủ động.",
                StatusSnapshot = stage,
                CreatedByRecruiterID = recruiterId,
                CreatedAt = DateTime.Now
            });
            await _context.SaveChangesAsync();

            return (true, "Đã lưu ứng viên vào Talent Pool và ghi nhận nguồn RecruiterSaved.", new
            {
                talentPoolCandidateId = talentPoolCandidate.TalentPoolCandidateID,
                queuedForMining = true,
                source = talentPoolCandidate.Source
            });
        }

        public async Task<(bool IsSuccess, string Message, object? Data)> GetDiscoverableCandidateDetailAsync(
            string candidateId,
            ClaimsPrincipal user)
        {
            if (string.IsNullOrWhiteSpace(candidateId)) return (false, "Mã ứng viên không hợp lệ.", null);

            var accountId = user.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            var recruiter = await RecruiterProfileHelper.EnsureRecruiterAsync(_context, accountId);
            if (recruiter == null) return (false, "Không tìm thấy thông tin nhà tuyển dụng.", null);

            var now = DateTime.UtcNow;
            var candidate = await _context.Candidates.AsNoTracking()
                .FirstOrDefaultAsync(item => item.CandidateID == candidateId
                    && item.RecruiterDiscoveryEnabled
                    && (!item.RecruiterDiscoveryExpiresAt.HasValue || item.RecruiterDiscoveryExpiresAt > now));
            if (candidate == null) return (false, "Hồ sơ không tồn tại hoặc ứng viên đã tắt quyền hiển thị.", null);

            var cv = await _context.CandidateCVs.AsNoTracking()
                .Where(item => item.CandidateID == candidateId)
                .OrderByDescending(item => item.CreatedAt)
                .FirstOrDefaultAsync();
            var candidateCvs = await _context.CandidateCVs.AsNoTracking()
                .Where(item => item.CandidateID == candidateId)
                .OrderByDescending(item => item.CreatedAt)
                .ToListAsync();
            var applicationCvIds = (await _context.Applications.AsNoTracking()
                .Where(item => candidateCvs.Select(cvItem => cvItem.CVID).Contains(item.CVID))
                .Select(item => item.CVID)
                .Distinct()
                .ToListAsync()).ToHashSet();
            var score = await (
                from evaluation in _context.AIEvaluations.AsNoTracking()
                join application in _context.Applications.AsNoTracking() on evaluation.ApplicationID equals application.ApplicationID
                join candidateCv in _context.CandidateCVs.AsNoTracking() on application.CVID equals candidateCv.CVID
                where candidateCv.CandidateID == candidateId
                select (decimal?)evaluation.FitScore
            ).MaxAsync() ?? null;

            var skills = cv == null ? new List<string>() : ExtractSkillNames(cv.CVExtractedSkills);
            var profileCvIds = candidateCvs.Select(item => item.CVID).ToList();
            var profileDomains = await _context.CandidateCvDomains.AsNoTracking()
                .Where(item => profileCvIds.Contains(item.CVID))
                .Select(item => item.Domain)
                .Where(item => item != null && item != "")
                .Distinct()
                .ToListAsync();
            if (profileDomains.Count == 0 && string.IsNullOrWhiteSpace(cv?.Major) == false)
            {
                profileDomains.Add(cv!.Major!.Trim());
            }
            var profilePositions = await (
                from application in _context.Applications.AsNoTracking()
                join job in _context.JobPostings.AsNoTracking() on application.JobID equals job.JobID
                join position in _context.Positions.AsNoTracking() on job.PositionID equals position.PositionID
                where profileCvIds.Contains(application.CVID)
                select position.PositionName
            ).Where(item => item != null && item != "").Distinct().ToListAsync();
            var publicCvs = candidateCvs.Select(item => new CandidatePublicCvResponse
            {
                CvId = item.CVID,
                DisplayName = string.IsNullOrWhiteSpace(item.FilePath) ? "CV không có tệp" : Path.GetFileName(item.FilePath),
                SourceLabel = item.SourceType switch
                {
                    "CvBuilder" => "CV tạo trực tuyến",
                    "Uploaded" => "CV tải lên",
                    "Stored" => "CV đã lưu",
                    _ => "CV trong hồ sơ"
                },
                CreatedAt = item.CreatedAt,
                IsApplicationSnapshot = applicationCvIds.Contains(item.CVID),
                FileUrl = candidate.RecruiterCvAllowed ? item.FilePath : null
            }).ToList();
            if (candidate.RecruiterCvAllowed)
            {
                var builderDocuments = await _context.CvBuilderDocuments.AsNoTracking()
                    .Where(item => item.CandidateID == candidateId)
                    .OrderByDescending(item => item.UpdatedAt)
                    .ToListAsync();
                publicCvs.AddRange(builderDocuments.Select(document => new CandidatePublicCvResponse
                {
                    CvId = $"builder:{document.Id}",
                    DisplayName = document.Name,
                    SourceLabel = "CV tạo trực tuyến",
                    CreatedAt = document.UpdatedAt,
                    IsApplicationSnapshot = false,
                    BuilderContentJson = candidate.RecruiterContactAllowed
                        ? document.ContentJson
                        : MaskBuilderContactJson(document.ContentJson),
                    BuilderSettingsJson = document.SettingsJson
                }));
            }
            return (true, "Lấy hồ sơ ứng viên thành công.", new CandidateDiscoverySearchResponse
            {
                CandidateId = candidate.CandidateID,
                DisplayName = candidate.RecruiterContactAllowed ? candidate.FullName : $"Ứng viên #{candidate.CandidateID[^6..]}",
                Major = cv?.Major,
                Address = candidate.RecruiterContactAllowed ? candidate.Address : GetPublicLocation(candidate.Address),
                YearsOfExperience = cv?.YearsOfExperience,
                HighestAiScore = score,
                SkillsJson = SerializeSkills(skills),
                ContactAllowed = candidate.RecruiterContactAllowed,
                CvAllowed = candidate.RecruiterCvAllowed,
                LatestCvUrl = candidate.RecruiterCvAllowed ? cv?.FilePath : null,
                ProfileDomains = profileDomains,
                ProfilePositions = profilePositions,
                PublicCvs = publicCvs,
                AlreadyInTalentPool = await _context.TalentPoolCandidates.AnyAsync(item =>
                    item.CandidateID == candidateId
                    && item.RecruiterID == recruiter.RecruiterID
                    && item.IsActive)
            });
        }

    }
}
