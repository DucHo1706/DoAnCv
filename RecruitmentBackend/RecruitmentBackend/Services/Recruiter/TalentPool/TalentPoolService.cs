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
        private readonly AppDbContext _context;

        public TalentPoolService(AppDbContext context)
        {
            _context = context;
        }

        public async Task<(bool IsSuccess, string Message, object Data)> GetTalentPoolCandidatesAsync(ClaimsPrincipal user)
        {
            string currentStep = "khởi tạo";
            try
            {
                string accountId = user.FindFirst(ClaimTypes.NameIdentifier)?.Value;

                if (string.IsNullOrWhiteSpace(accountId) == true)
                {
                    return (false, "Không xác định được tài khoản đang đăng nhập.", null);
                }

                currentStep = "kiểm tra recruiter";
                var recruiter = await RecruiterProfileHelper.EnsureRecruiterIdAsync(_context, accountId);

                if (recruiter == null)
                {
                    return (false, "Không tìm thấy thông tin Nhà tuyển dụng.", null);
                }

                currentStep = "đọc Talent Pool Candidates";
                var talentPoolCandidates = await _context.TalentPoolCandidates
                    .AsNoTracking()
                    .Where(poolItem => poolItem.IsActive == true && poolItem.RecruiterID == recruiter)
                    .OrderByDescending(poolItem => poolItem.LastUpdatedAt)
                    .Select(poolItem => new
                    {
                        poolItem.TalentPoolCandidateID,
                        poolItem.RecruiterID,
                        CandidateID = poolItem.CandidateID ?? string.Empty,
                        LatestCVID = poolItem.LatestCVID ?? string.Empty,
                        FullName = poolItem.FullName ?? string.Empty,
                        Email = poolItem.Email ?? string.Empty,
                        Phone = poolItem.Phone ?? string.Empty,
                        HighlightSkillsJson = poolItem.HighlightSkillsJson ?? string.Empty,
                        HighestAiScore = (int?)poolItem.HighestAiScore ?? 0,
                        HighestScoreJobTitle = poolItem.HighestScoreJobTitle ?? string.Empty,
                        CurrentAvailabilityStatus = poolItem.CurrentAvailabilityStatus ?? string.Empty,
                        poolItem.LastAppliedAt,
                        LastUpdatedAt = (DateTime?)poolItem.LastUpdatedAt ?? DateTime.UtcNow,
                        Source = poolItem.Source ?? string.Empty,
                        DomainJson = poolItem.DomainJson ?? "[]",
                        TargetPositionsJson = poolItem.TargetPositionsJson ?? "[]",
                        JobLevel = poolItem.JobLevel ?? string.Empty,
                        SourcingPriority = poolItem.SourcingPriority ?? "Normal",
                        SourcingStage = poolItem.SourcingStage ?? "Saved",
                        TagsJson = poolItem.TagsJson ?? "[]",
                        poolItem.ExpectedSalary,
                        poolItem.AvailableFrom
                    })
                    .ToListAsync();

                var candidateIds = talentPoolCandidates.Select(item => item.CandidateID).Distinct().ToList();
                var latestCvIds = talentPoolCandidates
                    .Where(item => string.IsNullOrWhiteSpace(item.LatestCVID) == false)
                    .Select(item => item.LatestCVID)
                    .Distinct()
                    .ToList();

                currentStep = "đọc CV mới nhất";
                var latestCvById = await _context.CandidateCVs
                    .AsNoTracking()
                    .Where(cv => latestCvIds.Contains(cv.CVID))
                    .Select(cv => new
                    {
                        cv.CVID,
                        FilePath = cv.FilePath ?? string.Empty,
                        CVExtractedSkills = cv.CVExtractedSkills ?? string.Empty
                    })
                    .ToDictionaryAsync(cv => cv.CVID);

                currentStep = "kiểm tra ứng viên đang có hồ sơ hoạt động";
                var candidatesWithActiveApplications = (await (
                    from application in _context.Applications.AsNoTracking()
                    join cv in _context.CandidateCVs.AsNoTracking() on application.CVID equals cv.CVID
                    join job in _context.JobPostings.AsNoTracking() on application.JobID equals job.JobID
                    where candidateIds.Contains(cv.CandidateID)
                          && ApplicationStatuses.ActiveStatuses.Contains(application.Status)
                          && job.Status == "Published"
                    select cv.CandidateID
                ).Distinct().ToListAsync()).ToHashSet();

                currentStep = "đọc kết quả đánh giá AI";
                var evaluationRows = await (
                    from evaluation in _context.AIEvaluations.AsNoTracking()
                    join application in _context.Applications.AsNoTracking() on evaluation.ApplicationID equals application.ApplicationID
                    join cv in _context.CandidateCVs.AsNoTracking() on application.CVID equals cv.CVID
                    where candidateIds.Contains(cv.CandidateID)
                    select new
                    {
                        CandidateID = cv.CandidateID ?? string.Empty,
                        evaluation.EvaluatedAt,
                        MatchedSkills = evaluation.MatchedSkills ?? string.Empty
                    }
                ).ToListAsync();

                var latestMatchedSkillsByCandidate = evaluationRows
                    .GroupBy(row => row.CandidateID)
                    .ToDictionary(group => group.Key, group => group.OrderByDescending(row => row.EvaluatedAt).First().MatchedSkills);

                var responseList = new List<TalentPoolCandidateResponse>();

                foreach (var poolCandidate in talentPoolCandidates)
                {
                    bool isInviteLocked = candidatesWithActiveApplications.Contains(poolCandidate.CandidateID);
                    string inviteLockReason = isInviteLocked
                        ? "Ứng viên đang tham gia quy trình tuyển dụng ở một vị trí khác."
                        : "";

                    var candidateSkills = ExtractSkillNames(poolCandidate.HighlightSkillsJson);
                    latestCvById.TryGetValue(poolCandidate.LatestCVID ?? "", out var latestCv);
                    if (latestCv != null)
                    {
                        AddSkills(candidateSkills, ExtractSkillNames(latestCv.CVExtractedSkills));
                    }
                    if (latestMatchedSkillsByCandidate.TryGetValue(poolCandidate.CandidateID, out var matchedSkills))
                    {
                        AddSkills(candidateSkills, ExtractSkillNames(matchedSkills));
                    }

                    var responseItem = new TalentPoolCandidateResponse();
                    responseItem.TalentPoolCandidateId = poolCandidate.TalentPoolCandidateID;
                    responseItem.CandidateId = poolCandidate.CandidateID;
                    responseItem.LatestCvId = poolCandidate.LatestCVID;

                    responseItem.LatestCvUrl = latestCv?.FilePath;
                    responseItem.FullName = poolCandidate.FullName;
                    responseItem.Email = poolCandidate.Email;
                    responseItem.Phone = poolCandidate.Phone;
                    responseItem.HighlightSkillsJson = SerializeSkills(candidateSkills);
                    responseItem.HighestAiScore = poolCandidate.HighestAiScore;
                    responseItem.HighestScoreJobTitle = poolCandidate.HighestScoreJobTitle;
                    responseItem.CurrentAvailabilityStatus = poolCandidate.CurrentAvailabilityStatus;
                    responseItem.LastAppliedAt = poolCandidate.LastAppliedAt;
                    responseItem.LastUpdatedAt = poolCandidate.LastUpdatedAt;
                responseItem.Source = poolCandidate.Source;
                responseItem.DomainJson = poolCandidate.DomainJson;
                responseItem.TargetPositionsJson = poolCandidate.TargetPositionsJson;
                responseItem.JobLevel = poolCandidate.JobLevel;
                responseItem.SourcingPriority = poolCandidate.SourcingPriority;
                responseItem.SourcingStage = poolCandidate.SourcingStage;
                responseItem.TagsJson = poolCandidate.TagsJson;
                responseItem.ExpectedSalary = poolCandidate.ExpectedSalary;
                responseItem.AvailableFrom = poolCandidate.AvailableFrom;
                    responseItem.IsInviteLocked = isInviteLocked;
                    responseItem.InviteLockReason = inviteLockReason;

                    responseList.Add(responseItem);
                }

                return (true, "Lấy danh sách Talent Pool thành công.", responseList);
            }
            catch (Exception ex)
            {
                return (false, $"Lỗi khi lấy danh sách Talent Pool tại bước {currentStep}: {ex.Message}", null);
            }
        }

        public async Task<(bool IsSuccess, string Message, object Data)> GetTalentPoolDetailAsync(string talentPoolCandidateId, ClaimsPrincipal user)
        {
            try
            {
                string accountId = user.FindFirst(ClaimTypes.NameIdentifier)?.Value;

                if (string.IsNullOrWhiteSpace(accountId) == true)
                {
                    return (false, "Không xác định được tài khoản đang đăng nhập.", null);
                }

                var recruiter = await RecruiterProfileHelper.EnsureRecruiterIdAsync(_context, accountId);

                if (recruiter == null)
                {
                    return (false, "Không tìm thấy thông tin Nhà tuyển dụng.", null);
                }

                var poolCandidate = await _context.TalentPoolCandidates
                    .FirstOrDefaultAsync(poolItem =>
                        poolItem.TalentPoolCandidateID == talentPoolCandidateId
                        && poolItem.RecruiterID == recruiter
                        && poolItem.IsActive == true
                    );

                if (poolCandidate == null)
                {
                    return (false, "Không tìm thấy ứng viên trong Talent Pool.", null);
                }

                bool isInviteLocked = false;
                string inviteLockReason = "";

                var activeApplication = await (
                    from application in _context.Applications
                    join cv in _context.CandidateCVs
                        on application.CVID equals cv.CVID
                    join job in _context.JobPostings
                        on application.JobID equals job.JobID
                    where cv.CandidateID == poolCandidate.CandidateID
                          && ApplicationStatuses.ActiveStatuses.Contains(application.Status)
                          && job.Status == "Published"
                    select new
                    {
                        application.ApplicationID,
                        application.Status,
                        job.JobID
                    }
                ).FirstOrDefaultAsync();

                if (activeApplication != null)
                {
                    isInviteLocked = true;
                    inviteLockReason = "Ứng viên đang tham gia quy trình tuyển dụng ở một vị trí khác.";
                }

                var candidateSkills = await BuildCandidateSkillsAsync(poolCandidate);
                await SyncTalentPoolSkillsIfNeededAsync(poolCandidate, candidateSkills);
                var inferredContext = await InferCandidateContextAsync(poolCandidate.CandidateID);

                var candidateResponse = new TalentPoolCandidateResponse();
                candidateResponse.TalentPoolCandidateId = poolCandidate.TalentPoolCandidateID;
                candidateResponse.CandidateId = poolCandidate.CandidateID;
                candidateResponse.LatestCvId = poolCandidate.LatestCVID;

                // Lookup CV file path
                if (!string.IsNullOrEmpty(poolCandidate.LatestCVID))
                {
                    var cv = await _context.CandidateCVs
                        .Where(c => c.CVID == poolCandidate.LatestCVID)
                        .Select(c => c.FilePath)
                        .FirstOrDefaultAsync();
                    candidateResponse.LatestCvUrl = cv;
                }
                candidateResponse.FullName = poolCandidate.FullName;
                candidateResponse.Email = poolCandidate.Email;
                candidateResponse.Phone = poolCandidate.Phone;
                candidateResponse.HighlightSkillsJson = SerializeSkills(candidateSkills);
                candidateResponse.HighestAiScore = poolCandidate.HighestAiScore;
                candidateResponse.HighestScoreJobTitle = poolCandidate.HighestScoreJobTitle;
                candidateResponse.CurrentAvailabilityStatus = poolCandidate.CurrentAvailabilityStatus;
                candidateResponse.LastAppliedAt = poolCandidate.LastAppliedAt;
                candidateResponse.LastUpdatedAt = poolCandidate.LastUpdatedAt;
                candidateResponse.Source = poolCandidate.Source;
                candidateResponse.DomainJson = HasJsonItems(poolCandidate.DomainJson)
                    ? poolCandidate.DomainJson
                    : SerializeCleanList(inferredContext.Domains);
                candidateResponse.TargetPositionsJson = HasJsonItems(poolCandidate.TargetPositionsJson)
                    ? poolCandidate.TargetPositionsJson
                    : SerializeCleanList(inferredContext.Positions);
                candidateResponse.JobLevel = poolCandidate.JobLevel;
                candidateResponse.SourcingPriority = poolCandidate.SourcingPriority;
                candidateResponse.SourcingStage = poolCandidate.SourcingStage;
                candidateResponse.TagsJson = poolCandidate.TagsJson;
                candidateResponse.ExpectedSalary = poolCandidate.ExpectedSalary;
                candidateResponse.AvailableFrom = poolCandidate.AvailableFrom;
                candidateResponse.IsInviteLocked = isInviteLocked;
                candidateResponse.InviteLockReason = inviteLockReason;

                var interactions = await _context.TalentPoolInteractions
                    .Where(interactionItem =>
                        interactionItem.TalentPoolCandidateID == poolCandidate.TalentPoolCandidateID
                    )
                    .OrderByDescending(interactionItem => interactionItem.CreatedAt)
                    .ToListAsync();

                var timeline = new List<TalentPoolInteractionResponse>();

                foreach (var interaction in interactions)
                {
                    var timelineItem = new TalentPoolInteractionResponse();
                    timelineItem.InteractionId = interaction.InteractionID;
                    timelineItem.TalentPoolCandidateId = interaction.TalentPoolCandidateID;
                    timelineItem.ApplicationId = interaction.ApplicationID;
                    timelineItem.JobId = interaction.JobID;
                    timelineItem.Type = interaction.Type;
                    timelineItem.Title = interaction.Title;
                    timelineItem.Content = interaction.Content;
                    timelineItem.AiScore = interaction.AiScore;
                    timelineItem.StatusSnapshot = interaction.StatusSnapshot;
                    timelineItem.CreatedByRecruiterId = interaction.CreatedByRecruiterID;
                    timelineItem.CreatedAt = interaction.CreatedAt;

                    timeline.Add(timelineItem);
                }

                var response = new TalentPoolDetailResponse();
                response.Candidate = candidateResponse;
                response.Timeline = timeline;

                return (true, "Lấy chi tiết Talent Pool thành công.", response);
            }
            catch (Exception ex)
            {
                return (false, "Lỗi khi lấy chi tiết Talent Pool: " + ex.Message, null);
            }
        }

    }
}
