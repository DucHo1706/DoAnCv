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
        public async Task<(bool IsSuccess, string Message, object Data)> AddTalentPoolNoteAsync(string talentPoolCandidateId, AddTalentPoolNoteRequest request, ClaimsPrincipal user)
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

                if (request == null || string.IsNullOrWhiteSpace(request.Note) == true)
                {
                    return (false, "Vui lòng nhập nội dung ghi chú.", null);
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

                string noteContent = request.Note.Trim();

                var interaction = new TalentPoolInteraction();
                interaction.TalentPoolCandidateID = poolCandidate.TalentPoolCandidateID;
                interaction.ApplicationID = null;
                interaction.JobID = null;
                interaction.Type = "HrNote";
                interaction.Title = "HR thêm ghi chú";
                interaction.Content = noteContent;
                interaction.AiScore = null;
                interaction.StatusSnapshot = poolCandidate.CurrentAvailabilityStatus;
                interaction.CreatedByRecruiterID = recruiter;
                interaction.CreatedAt = DateTime.Now;

                await _context.TalentPoolInteractions.AddAsync(interaction);

                poolCandidate.LastUpdatedAt = DateTime.Now;

                await _context.SaveChangesAsync();

                var response = new TalentPoolInteractionResponse();
                response.InteractionId = interaction.InteractionID;
                response.TalentPoolCandidateId = interaction.TalentPoolCandidateID;
                response.ApplicationId = interaction.ApplicationID;
                response.JobId = interaction.JobID;
                response.Type = interaction.Type;
                response.Title = interaction.Title;
                response.Content = interaction.Content;
                response.AiScore = interaction.AiScore;
                response.StatusSnapshot = interaction.StatusSnapshot;
                response.CreatedByRecruiterId = interaction.CreatedByRecruiterID;
                response.CreatedAt = interaction.CreatedAt;

                return (true, "Đã thêm ghi chú vào Talent Pool.", response);
            }
            catch (Exception ex)
            {
                return (false, "Lỗi khi thêm ghi chú Talent Pool: " + ex.Message, null);
            }
        }

        public async Task<(bool IsSuccess, string Message, object? Data)> UpdateTalentPoolNoteAsync(
            string talentPoolCandidateId,
            string interactionId,
            AddTalentPoolNoteRequest request,
            ClaimsPrincipal user)
        {
            try
            {
                string? accountId = user.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                if (string.IsNullOrWhiteSpace(accountId))
                    return (false, "Không xác định được tài khoản đang đăng nhập.", null);

                var recruiterId = await RecruiterProfileHelper.EnsureRecruiterIdAsync(_context, accountId);
                if (recruiterId == null)
                    return (false, "Không tìm thấy thông tin Nhà tuyển dụng.", null);

                if (request == null || string.IsNullOrWhiteSpace(request.Note))
                    return (false, "Vui lòng nhập nội dung ghi chú.", null);

                var interaction = await _context.TalentPoolInteractions
                    .FirstOrDefaultAsync(i =>
                        i.InteractionID == interactionId
                        && i.TalentPoolCandidateID == talentPoolCandidateId
                        && i.CreatedByRecruiterID == recruiterId
                        && i.Type == "HrNote");

                if (interaction == null)
                    return (false, "Không tìm thấy ghi chú để chỉnh sửa.", null);

                interaction.Content = request.Note.Trim();
                await _context.SaveChangesAsync();

                return (true, "Đã cập nhật ghi chú.", new
                {
                    interactionId = interaction.InteractionID,
                    content = interaction.Content
                });
            }
            catch (Exception ex)
            {
                return (false, "Lỗi khi cập nhật ghi chú: " + ex.Message, null);
            }
        }

        public async Task<(bool IsSuccess, string Message)> DeleteTalentPoolNoteAsync(
            string talentPoolCandidateId,
            string interactionId,
            ClaimsPrincipal user)
        {
            try
            {
                string? accountId = user.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                if (string.IsNullOrWhiteSpace(accountId))
                    return (false, "Không xác định được tài khoản đang đăng nhập.");

                var recruiterId = await RecruiterProfileHelper.EnsureRecruiterIdAsync(_context, accountId);
                if (recruiterId == null)
                    return (false, "Không tìm thấy thông tin Nhà tuyển dụng.");

                var interaction = await _context.TalentPoolInteractions
                    .FirstOrDefaultAsync(i =>
                        i.InteractionID == interactionId
                        && i.TalentPoolCandidateID == talentPoolCandidateId
                        && i.CreatedByRecruiterID == recruiterId
                        && i.Type == "HrNote");

                if (interaction == null)
                    return (false, "Không tìm thấy ghi chú để xóa.");

                _context.TalentPoolInteractions.Remove(interaction);
                await _context.SaveChangesAsync();
                return (true, "Đã xóa ghi chú.");
            }
            catch (Exception ex)
            {
                return (false, "Lỗi khi xóa ghi chú: " + ex.Message);
            }
        }

        public async Task<(bool IsSuccess, string Message, object Data)> GetInviteSuggestionsAsync(string talentPoolCandidateId, ClaimsPrincipal user)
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

                bool isLocked = false;
                string lockReason = "";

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
                    isLocked = true;
                    lockReason = "Ứng viên đang tham gia quy trình tuyển dụng ở một vị trí khác.";
                }

                var candidateSkills = await BuildCandidateSkillsAsync(poolCandidate);
                await SyncTalentPoolSkillsIfNeededAsync(poolCandidate, candidateSkills);
                var inferredContext = await InferCandidateContextAsync(poolCandidate.CandidateID);

                DateTime todayVietnam = JobLifecyclePolicy.TodayVietnam;
                var openJobs = await (
                    from job in _context.JobPostings
                    join position in _context.Positions
                        on job.PositionID equals position.PositionID
                    join branch in _context.Branches
                        on job.BranchID equals branch.BranchID
                    where job.Status == "Published"
                          && (!job.StartDate.HasValue || job.StartDate.Value.Date <= todayVietnam)
                          && job.Deadline.Date >= todayVietnam
                          && job.RecruiterID == recruiter
                    select new
                    {
                        job.JobID,
                        PositionName = position.PositionName ?? string.Empty,
                        BranchName = branch.BranchName ?? string.Empty,
                        JobDescription = job.JobDescription ?? string.Empty,
                        JobRequirement = job.JobRequirement ?? string.Empty,
                        JDExtractedSkills = job.JDExtractedSkills ?? string.Empty,
                        job.SalaryMin,
                        job.SalaryMax,
                        job.Deadline
                    }
                ).ToListAsync();

                // JDExtractedSkills của các tin cũ có thể đang là [] vì luồng tạo tin
                // chưa bóc tách kỹ năng. Dùng danh mục kỹ năng đã duyệt để khôi phục
                // khả năng đối sánh trực tiếp từ mô tả/yêu cầu công việc.
                var approvedSkillNames = await _context.Skills
                    .AsNoTracking()
                    .Where(skill => skill.IsApproved == true)
                    .Select(skill => skill.Name ?? string.Empty)
                    .ToListAsync();

                var suggestedJobs = new List<TalentPoolSuggestedJobResponse>();

                foreach (var job in openJobs)
                {
                    var jobSkills = ExtractSkillNames(job.JDExtractedSkills);

                    if (jobSkills.Count == 0)
                    {
                        string jobText = (job.JobRequirement ?? "") + " " + (job.JobDescription ?? "");

                        foreach (string knownSkill in approvedSkillNames)
                        {
                            if (ContainsSkill(jobText, knownSkill))
                            {
                                AddSkills(jobSkills, new List<string> { knownSkill });
                            }
                        }

                        // Kỹ năng mới lấy từ CV có thể chưa được admin duyệt vào danh mục.
                        foreach (string candidateSkill in candidateSkills)
                        {
                            if (ContainsSkill(jobText, candidateSkill))
                            {
                                AddSkills(jobSkills, new List<string> { candidateSkill });
                            }
                        }
                    }

                    var matchedSkills = new List<string>();

                    foreach (string candidateSkill in candidateSkills)
                    {
                        foreach (string jobSkill in jobSkills)
                        {
                            bool isSameSkill = AreSkillsEquivalent(candidateSkill, jobSkill);

                            if (isSameSkill == true && HasSkill(matchedSkills, candidateSkill) == false)
                            {
                                matchedSkills.Add(candidateSkill);
                            }
                        }
                    }

                    int matchScore = CalculateMatchScore(candidateSkills, jobSkills, matchedSkills);
                    var missingSkills = jobSkills
                        .Where(jobSkill => matchedSkills.Any(matched => AreSkillsEquivalent(matched, jobSkill)) == false)
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .ToList();

                    string reason = "Chưa tìm thấy kỹ năng khớp rõ ràng.";

                    if (matchedSkills.Count > 0)
                    {
                        reason = $"Có bằng chứng cho {matchedSkills.Count}/{jobSkills.Count} kỹ năng trong yêu cầu tin.";
                    }

                    var suggestedJob = new TalentPoolSuggestedJobResponse();
                    suggestedJob.JobId = job.JobID;
                    suggestedJob.JobTitle = job.PositionName;
                    suggestedJob.BranchName = job.BranchName;
                    suggestedJob.MatchScore = matchScore;
                    suggestedJob.MatchedSkills = matchedSkills;
                    suggestedJob.MissingSkills = missingSkills;
                    suggestedJob.JobSkillCount = jobSkills.Count;
                    suggestedJob.Reason = reason;
                    suggestedJob.SalaryRange = (job.SalaryMin == 0 && job.SalaryMax == 0) ? "Thỏa thuận" : (job.SalaryMax == 0 ? job.SalaryMin + " triệu" : job.SalaryMin + " - " + job.SalaryMax + " triệu");
                    suggestedJob.Deadline = job.Deadline.ToString("yyyy-MM-dd");

                    suggestedJobs.Add(suggestedJob);
                }

                suggestedJobs = suggestedJobs
                    .OrderByDescending(jobItem => jobItem.MatchScore)
                    .ThenBy(jobItem => jobItem.JobTitle)
                    .ToList();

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
                // Invite suggestions dùng cùng DTO với trang chi tiết. Không bỏ qua
                // context sourcing ở đây, nếu không frontend sẽ nhận bản candidate
                // thiếu Domain/Position/Stage và hiển thị "chưa có thông tin".
                candidateResponse.DomainJson = HasJsonItems(poolCandidate.DomainJson)
                    ? poolCandidate.DomainJson
                    : SerializeCleanList(inferredContext.Domains);
                candidateResponse.TargetPositionsJson = HasJsonItems(poolCandidate.TargetPositionsJson)
                    ? poolCandidate.TargetPositionsJson
                    : SerializeCleanList(inferredContext.Positions);
                candidateResponse.JobLevel = poolCandidate.JobLevel;
                candidateResponse.SourcingPriority = poolCandidate.SourcingPriority;
                candidateResponse.SourcingStage = poolCandidate.SourcingStage;
                candidateResponse.TagsJson = poolCandidate.TagsJson ?? "[]";
                candidateResponse.ExpectedSalary = poolCandidate.ExpectedSalary;
                candidateResponse.AvailableFrom = poolCandidate.AvailableFrom;
                candidateResponse.IsInviteLocked = isLocked;
                candidateResponse.InviteLockReason = lockReason;

                var response = new TalentPoolInviteSuggestionResponse();
                response.IsLocked = isLocked;
                response.LockReason = lockReason;
                response.Candidate = candidateResponse;
                response.SuggestedJobs = suggestedJobs;

                return (true, "Lấy danh sách job gợi ý thành công.", response);
            }
            catch (Exception ex)
            {
                return (false, "Lỗi khi lấy danh sách job gợi ý: " + ex.Message, null);
            }
        }

        public async Task<(bool IsSuccess, string Message, object Data)> UpdateTalentPoolProfileAsync(
            string talentPoolCandidateId,
            UpdateTalentPoolProfileRequest request,
            ClaimsPrincipal user)
        {
            try
            {
                if (request == null) return (false, "Dữ liệu cập nhật không hợp lệ.", null);
                var accountId = user.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                var recruiterId = await RecruiterProfileHelper.EnsureRecruiterIdAsync(_context, accountId);
                if (recruiterId == null) return (false, "Không tìm thấy thông tin nhà tuyển dụng.", null);
                var item = await _context.TalentPoolCandidates.FirstOrDefaultAsync(x =>
                    x.TalentPoolCandidateID == talentPoolCandidateId
                    && x.RecruiterID == recruiterId
                    && x.IsActive);
                if (item == null) return (false, "Không tìm thấy ứng viên trong Talent Pool.", null);

                var allowedStages = new[] { "Saved", "Reviewed", "ContactPlanned", "Contacted", "Responded", "Interested", "Screening", "Interview", "Archived", "NotSuitable" };
                var allowedPriorities = new[] { "Low", "Normal", "High" };
                if (!allowedStages.Contains(request.SourcingStage ?? "", StringComparer.OrdinalIgnoreCase)) return (false, "Trạng thái sourcing không hợp lệ.", null);
                if (!allowedPriorities.Contains(request.SourcingPriority ?? "", StringComparer.OrdinalIgnoreCase)) return (false, "Mức ưu tiên không hợp lệ.", null);
                if (request.ExpectedSalary < 0) return (false, "Mức lương kỳ vọng không hợp lệ.", null);

                item.DomainJson = SerializeCleanList(request.Domains);
                item.TargetPositionsJson = SerializeCleanList(request.TargetPositions);
                item.TagsJson = SerializeCleanList(request.Tags);
                item.JobLevel = request.JobLevel?.Trim();
                item.SourcingPriority = request.SourcingPriority;
                item.SourcingStage = request.SourcingStage;
                item.ExpectedSalary = request.ExpectedSalary;
                item.AvailableFrom = request.AvailableFrom;
                item.LastUpdatedAt = DateTime.Now;
                await _context.SaveChangesAsync();
                return (true, "Đã cập nhật thông tin sourcing của ứng viên.", new
                {
                    item.TalentPoolCandidateID,
                    item.DomainJson,
                    item.TargetPositionsJson,
                    item.JobLevel,
                    item.SourcingPriority,
                    item.SourcingStage,
                    item.TagsJson,
                    item.ExpectedSalary,
                    item.AvailableFrom
                });
            }
            catch (Exception ex)
            {
                return (false, "Không thể cập nhật thông tin sourcing: " + ex.Message, null);
            }
        }

        private static string SerializeCleanList(IEnumerable<string> values)
        {
            var clean = (values ?? Array.Empty<string>())
                .Where(value => !string.IsNullOrWhiteSpace(value))
                .Select(value => value.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Take(30)
                .ToList();
            return JsonSerializer.Serialize(clean);
        }

        public async Task<(bool IsSuccess, string Message)> RemoveTalentPoolCandidateAsync(
            string talentPoolCandidateId,
            ClaimsPrincipal user)
        {
            string accountId = user.FindFirst(ClaimTypes.NameIdentifier)?.Value;

            if (string.IsNullOrWhiteSpace(accountId))
            {
                return (false, "Không xác định được tài khoản đang đăng nhập.");
            }

            string? recruiterId = await RecruiterProfileHelper.EnsureRecruiterIdAsync(_context, accountId);

            if (recruiterId == null)
            {
                return (false, "Không tìm thấy thông tin nhà tuyển dụng.");
            }

            var poolCandidate = await _context.TalentPoolCandidates
                .FirstOrDefaultAsync(item =>
                    item.TalentPoolCandidateID == talentPoolCandidateId
                    && item.RecruiterID == recruiterId
                    && item.IsActive);

            if (poolCandidate == null)
            {
                return (false, "Không tìm thấy ứng viên trong kho tiềm năng.");
            }

            // Soft delete: keep the candidate account, CV, applications and audit timeline intact.
            poolCandidate.IsActive = false;
            poolCandidate.LastUpdatedAt = DateTime.Now;
            await _context.SaveChangesAsync();

            return (true, "Đã loại ứng viên khỏi kho tiềm năng.");
        }

        public async Task<(bool IsSuccess, string Message, object Data)> SaveFromApplicationAsync(
            string applicationId,
            ClaimsPrincipal user)
        {
            try
            {
                string? accountId = user.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                if (string.IsNullOrWhiteSpace(accountId))
                {
                    return (false, "Không xác định được tài khoản đang đăng nhập.", null);
                }

                string? recruiterId = await RecruiterProfileHelper.EnsureRecruiterIdAsync(_context, accountId);

                if (string.IsNullOrWhiteSpace(recruiterId))
                {
                    return (false, "Không tìm thấy thông tin Nhà tuyển dụng.", null);
                }

                var application = await _context.Applications
                    .AsNoTracking()
                    .FirstOrDefaultAsync(a => a.ApplicationID == applicationId);

                if (application == null)
                {
                    return (false, "Không tìm thấy hồ sơ ứng tuyển.", null);
                }

                var job = await _context.JobPostings
                    .AsNoTracking()
                    .FirstOrDefaultAsync(j => j.JobID == application.JobID);

                if (job == null)
                {
                    return (false, "Không tìm thấy tin tuyển dụng tương ứng.", null);
                }

                bool hasAccess = job.RecruiterID == recruiterId
                    || string.IsNullOrEmpty(job.RecruiterID)
                    || (!string.IsNullOrWhiteSpace(job.BranchID) && await _context.RecruiterBranches
                        .AsNoTracking()
                        .AnyAsync(rb => rb.RecruiterID == recruiterId && rb.BranchID == job.BranchID));

                if (!hasAccess)
                {
                    return (false, "Bạn không có quyền lưu ứng viên từ tin tuyển dụng này.", null);
                }

                var applicationCv = await _context.CandidateCVs
                    .AsNoTracking()
                    .FirstOrDefaultAsync(cv => cv.CVID == application.CVID);

                if (applicationCv == null)
                {
                    return (false, "Không tìm thấy CV của hồ sơ ứng tuyển.", null);
                }

                var candidate = await _context.Candidates
                    .AsNoTracking()
                    .FirstOrDefaultAsync(c => c.CandidateID == applicationCv.CandidateID);

                if (candidate == null)
                {
                    return (false, "Không tìm thấy thông tin ứng viên.", null);
                }

                var candidateAccount = await _context.Accounts
                    .AsNoTracking()
                    .FirstOrDefaultAsync(a => a.AccountID == candidate.AccountID);

                var latestCv = await _context.CandidateCVs
                    .AsNoTracking()
                    .Where(cv => cv.CandidateID == candidate.CandidateID)
                    .OrderByDescending(cv => cv.CreatedAt)
                    .FirstOrDefaultAsync();

                var aiEvaluation = await _context.AIEvaluations
                    .AsNoTracking()
                    .FirstOrDefaultAsync(ai => ai.ApplicationID == application.ApplicationID);

                string jobTitle = await _context.Positions
                    .AsNoTracking()
                    .Where(p => p.PositionID == job.PositionID)
                    .Select(p => p.PositionName)
                    .FirstOrDefaultAsync() ?? "Chưa cập nhật";

                var existing = await _context.TalentPoolCandidates
                    .FirstOrDefaultAsync(tp => tp.CandidateID == candidate.CandidateID && tp.RecruiterID == recruiterId);

                bool alreadyExisted = existing != null && existing.IsActive;

                if (existing == null)
                {
                    existing = new TalentPoolCandidate
                    {
                        CandidateID = candidate.CandidateID,
                        RecruiterID = recruiterId,
                        SourcingStage = "Saved",
                        SourcingPriority = "Normal",
                        Source = "CampaignManual",
                        CurrentAvailabilityStatus = "Available",
                        IsActive = true
                    };
                    await _context.TalentPoolCandidates.AddAsync(existing);
                }
                else if (!existing.IsActive)
                {
                    existing.IsActive = true;
                    existing.Source = "CampaignManual";
                }

                existing.LatestCVID = latestCv?.CVID ?? applicationCv.CVID;
                existing.FullName = candidate.FullName;
                existing.Email = candidateAccount?.Email ?? existing.Email ?? string.Empty;
                existing.Phone = candidate.Phone;
                existing.LastAppliedAt = application.AppliedAt;
                existing.LastUpdatedAt = DateTime.Now;

                var highlightSkills = ExtractSkillNames(existing.HighlightSkillsJson);
                AddSkills(highlightSkills, ExtractSkillNames(applicationCv.CVExtractedSkills));
                if (latestCv != null)
                {
                    AddSkills(highlightSkills, ExtractSkillNames(latestCv.CVExtractedSkills));
                }
                if (aiEvaluation != null)
                {
                    AddSkills(highlightSkills, ExtractSkillNames(aiEvaluation.MatchedSkills));
                    int fitScore = Convert.ToInt32(Math.Round(aiEvaluation.FitScore));
                    if (fitScore > existing.HighestAiScore)
                    {
                        existing.HighestAiScore = fitScore;
                        existing.HighestScoreJobTitle = jobTitle;
                    }
                }
                existing.HighlightSkillsJson = SerializeSkills(highlightSkills);

                if (!alreadyExisted)
                {
                    var interaction = new TalentPoolInteraction
                    {
                        TalentPoolCandidateID = existing.TalentPoolCandidateID,
                        ApplicationID = application.ApplicationID,
                        JobID = job.JobID,
                        Type = "ManualSave",
                        Title = "HR lưu thủ công từ chiến dịch",
                        Content = $"Lưu ứng viên từ chiến dịch vị trí {jobTitle}.",
                        AiScore = aiEvaluation != null ? Convert.ToInt32(Math.Round(aiEvaluation.FitScore)) : null,
                        StatusSnapshot = application.Status,
                        CreatedByRecruiterID = recruiterId,
                        CreatedAt = DateTime.Now
                    };
                    await _context.TalentPoolInteractions.AddAsync(interaction);
                }

                await _context.SaveChangesAsync();

                return (true,
                    alreadyExisted
                        ? "Ứng viên đã có sẵn trong Talent Pool của bạn."
                        : "Đã lưu ứng viên vào Talent Pool thành công.",
                    new
                    {
                        talentPoolCandidateId = existing.TalentPoolCandidateID,
                        candidateId = existing.CandidateID,
                        alreadyExisted
                    });
            }
            catch (Exception ex)
            {
                return (false, "Lỗi khi lưu ứng viên vào Talent Pool: " + ex.Message, null);
            }
        }

    }
}
