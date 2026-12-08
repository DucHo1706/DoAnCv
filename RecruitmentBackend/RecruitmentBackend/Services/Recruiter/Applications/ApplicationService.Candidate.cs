using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RecruitmentBackend.Controllers;
using RecruitmentBackend.Data;
using RecruitmentBackend.DTOs.Responses;
using RecruitmentBackend.Interfaces;
using RecruitmentBackend.Utilities;
using RecruitmentBackend.Models;
using RecruitmentBackend.Constants;
using RecruitmentBackend.DTOs.Requests;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Claims;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Threading.Tasks;
using System.Net.Http;
using Microsoft.AspNetCore.SignalR;
using RecruitmentBackend.Background;
using RecruitmentBackend.Hubs;

namespace RecruitmentBackend.Services
{
    public partial class ApplicationService
    {
        public async Task<(bool IsSuccess, string Message, object Data)> RetryAiEvaluationAsync(
            string applicationId,
            ClaimsPrincipal user)
        {
            var accountId = user.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrWhiteSpace(accountId))
                return (false, "Không xác định được tài khoản đang đăng nhập.", null);

            var applicationData = await (
                from application in _context.Applications
                join cv in _context.CandidateCVs on application.CVID equals cv.CVID
                join candidate in _context.Candidates on cv.CandidateID equals candidate.CandidateID
                join job in _context.JobPostings on application.JobID equals job.JobID
                where application.ApplicationID == applicationId
                select new { application, cv, candidateAccountId = candidate.AccountID, job }
            ).FirstOrDefaultAsync();

            bool isAdmin = user.IsInRole("Admin");
            bool isCandidateOwner = applicationData != null && string.Equals(applicationData.candidateAccountId, accountId, StringComparison.Ordinal);
            bool isRecruiterOwnerOrBranch = false;

            if (applicationData != null && !isAdmin && !isCandidateOwner && (user.IsInRole("Recruiter") || user.IsInRole("HR")))
            {
                var recruiter = await _context.Recruiters
                    .AsNoTracking()
                    .FirstOrDefaultAsync(r => r.AccountID == accountId);
                if (recruiter != null)
                {
                    isRecruiterOwnerOrBranch = await CanRecruiterAccessJobAsync(recruiter.RecruiterID, applicationData.job);
                }
            }

            if (applicationData == null || (!isAdmin && !isCandidateOwner && !isRecruiterOwnerOrBranch))
                return (false, "Không tìm thấy hồ sơ ứng tuyển hoặc bạn không có quyền thao tác.", null);

            var evaluation = await _context.AIEvaluations
                .FirstOrDefaultAsync(item => item.ApplicationID == applicationId);
            if (!isAdmin && !isRecruiterOwnerOrBranch
                && evaluation != null
                && !string.Equals(evaluation.Classification, "AI_ERROR", StringComparison.OrdinalIgnoreCase)
                && HasCompleteDetailedAnalysis(evaluation.Reason))
                return (false, "Hồ sơ đã có kết quả AI và không cần phân tích lại.", null);

            byte[] fileBytes = Array.Empty<byte>();
            var fileName = "CV.pdf";
            var contentType = "application/pdf";
            var structuredText = applicationData.cv.SourceType == "CvBuilder"
                ? applicationData.cv.RawText
                : null;

            if (string.IsNullOrWhiteSpace(structuredText))
            {
                if (string.IsNullOrWhiteSpace(applicationData.cv.FilePath)
                    || !Uri.TryCreate(applicationData.cv.FilePath, UriKind.Absolute, out var fileUri))
                {
                    return (false, "Không tìm thấy tệp CV đã nộp để chạy lại phân tích.", null);
                }

                try
                {
                    var client = _httpClientFactory.CreateClient();
                    fileBytes = await client.GetByteArrayAsync(fileUri);
                    fileName = CvFileNameHelper.GetDisplayName(fileUri.LocalPath, "CV.pdf");
                    contentType = Path.GetExtension(fileName).ToLowerInvariant() switch
                    {
                        ".docx" => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
                        ".png" => "image/png",
                        ".jpg" or ".jpeg" => "image/jpeg",
                        ".webp" => "image/webp",
                        _ => "application/pdf"
                    };
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Không tải được CV để phân tích lại {applicationId}: {ex.Message}");
                    return (false, "Không tải được tệp CV đã nộp. Vui lòng liên hệ nhà tuyển dụng để được hỗ trợ.", null);
                }
            }
            else
            {
                fileBytes = new byte[] { 0 };
                fileName = "CV-truc-tuyen.pdf";
            }

            if (evaluation != null)
            {
                _context.AIEvaluations.Remove(evaluation);
                await _context.SaveChangesAsync();
            }

            var queued = await _aiEvaluationQueue.EnqueueAsync(
                new AiEvaluationWorkItem(applicationId, fileBytes, fileName, contentType, structuredText));

            return (true,
                queued
                    ? "Hệ thống đã bắt đầu phân tích lại hồ sơ. Bạn không cần nộp CV lần nữa."
                    : "Hàng đợi phân tích AI đang bận. Hồ sơ đã được ghi nhận và sẽ được xử lý lại tự động.",
                new
                {
                    applicationId,
                    aiStatus = "Processing"
                });
        }

        public async Task<(bool IsSuccess, string Message, object Data)> WithdrawApplicationAsync(
            string applicationId,
            ClaimsPrincipal user)
        {
            var accountId = user.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrWhiteSpace(accountId))
                return (false, "Không xác định được tài khoản đang đăng nhập.", null);

            var applicationData = await (
                from item in _context.Applications
                join cv in _context.CandidateCVs on item.CVID equals cv.CVID
                join candidate in _context.Candidates on cv.CandidateID equals candidate.CandidateID
                where item.ApplicationID == applicationId && candidate.AccountID == accountId
                select new { Application = item, Snapshot = cv }
            ).FirstOrDefaultAsync();

            if (applicationData == null)
                return (false, "Không tìm thấy hồ sơ ứng tuyển hoặc bạn không có quyền rút hồ sơ này.", null);

            var application = applicationData.Application;

            if (!string.Equals(application.Status, "Applied", StringComparison.OrdinalIgnoreCase))
                return (false, "Chỉ có thể rút hồ sơ khi đang ở trạng thái Đã nộp và HR chưa bắt đầu xử lý.", null);

            var hasInterview = await _context.InterviewSchedules
                .AnyAsync(item => item.ApplicationID == applicationId);
            var hasHrInteraction = await _context.TalentPoolInteractions
                .AnyAsync(item => item.ApplicationID == applicationId);
            if (hasInterview || hasHrInteraction)
                return (false, "Hồ sơ đã được nhà tuyển dụng xử lý nên không thể rút để nộp lại.", null);

            _context.Applications.Remove(application);
            await _context.SaveChangesAsync();

            // CandidateCV được tạo riêng cho mỗi lần nộp. Xóa snapshot sau khi đã
            // xóa đơn, nhưng giữ nguyên CvBuilderDocument/ hồ sơ gốc để nộp lại.
            var snapshotStillUsed = await _context.Applications
                .AnyAsync(item => item.CVID == applicationData.Snapshot.CVID);
            if (!snapshotStillUsed)
            {
                _context.CandidateCVs.Remove(applicationData.Snapshot);
                await _context.SaveChangesAsync();
            }

            return (true, "Đã rút hồ sơ ứng tuyển. Bạn có thể chọn CV và nộp lại cho vị trí này.", new
            {
                applicationId,
                jobId = application.JobID
            });
        }


        public async Task<(bool IsSuccess, string Message, object Data)> GetMyApplicationsAsync(ClaimsPrincipal user)
        {
            try
            {
                string accountId = user.FindFirst(ClaimTypes.NameIdentifier)?.Value;

                if (string.IsNullOrWhiteSpace(accountId) == true)
                {
                    return (false, "Không xác định được tài khoản đang đăng nhập.", null);
                }

                var candidate = await _context.Candidates
                    .FirstOrDefaultAsync(candidateItem => candidateItem.AccountID == accountId);

                if (candidate == null)
                {
                    return (false, "Không tìm thấy thông tin Ứng viên.", null);
                }

                var rawApplications = await (
                    from app in _context.Applications.AsNoTracking()
                    join cv in _context.CandidateCVs.AsNoTracking() on app.CVID equals cv.CVID
                    where cv.CandidateID == candidate.CandidateID
                    join job in _context.JobPostings.AsNoTracking() on app.JobID equals job.JobID
                    join ai in _context.AIEvaluations.AsNoTracking() on app.ApplicationID equals ai.ApplicationID into aiGrp
                    from ai in aiGrp.DefaultIfEmpty()
                    join pos in _context.Positions.AsNoTracking() on job.PositionID equals pos.PositionID into posGrp
                    from pos in posGrp.DefaultIfEmpty()
                    orderby app.AppliedAt descending
                    select new
                    {
                        id = app.ApplicationID,
                        candidateId = cv.CandidateID,
                        jobId = app.JobID,
                        cvId = cv.CVID,
                        cvUrl = cv.FilePath,
                        appliedAt = app.AppliedAt,
                        status = app.Status,
                        jobTitle = pos != null ? pos.PositionName : "Chưa cập nhật",
                        hasAiEvaluation = ai != null,
                        aiScore = ai != null ? ai.FitScore : 0,
                        aiReason = ai != null ? ai.Reason : "AI đang phân tích",
                        matchedSkills = ai != null ? ai.MatchedSkills : "[]",
                        missingSkills = ai != null ? ai.MissingSkills : "[]",
                        classification = ai != null ? ai.Classification : null,
                        criteriaResultsJson = ai != null ? ai.CriteriaResultsJson : null
                    }
                ).ToListAsync();

                var applicationIds = rawApplications.Select(item => item.id).ToList();
                var schedulesByApplicationId = await _context.InterviewSchedules
                    .AsNoTracking()
                    .Where(schedule => applicationIds.Contains(schedule.ApplicationID))
                    .ToDictionaryAsync(schedule => schedule.ApplicationID);

                var rejectionRows = await _context.TalentPoolInteractions
                    .AsNoTracking()
                    .Where(interaction => interaction.ApplicationID != null
                        && applicationIds.Contains(interaction.ApplicationID)
                        && interaction.Type == "Rejected")
                    .OrderByDescending(interaction => interaction.CreatedAt)
                    .Select(interaction => new { ApplicationID = interaction.ApplicationID!, interaction.Content, interaction.CreatedAt })
                    .ToListAsync();
                var rejectionByApplicationId = rejectionRows
                    .GroupBy(interaction => interaction.ApplicationID)
                    .ToDictionary(group => group.Key, group => group.First().Content);

                var applications = new List<object>();

                foreach (var application in rawApplications)
                {
                    List<CriteriaScoreResult> criteriaResults = new List<CriteriaScoreResult>();
                    List<string> matchedSkillsList = new List<string>();
                    List<string> missingSkillsList = new List<string>();

                    if (string.IsNullOrWhiteSpace(application.criteriaResultsJson) == false)
                    {
                        try
                        {
                            var parsedCriteriaResults = JsonSerializer.Deserialize<List<CriteriaScoreResult>>(
                                application.criteriaResultsJson
                            );

                            if (parsedCriteriaResults != null)
                            {
                                criteriaResults = parsedCriteriaResults;
                            }
                        }
                        catch
                        {
                            criteriaResults = new List<CriteriaScoreResult>();
                        }
                    }

                    if (string.IsNullOrWhiteSpace(application.matchedSkills) == false)
                    {
                        try
                        {
                            var parsedMatchedSkills = JsonSerializer.Deserialize<List<string>>(
                                application.matchedSkills
                            );

                            if (parsedMatchedSkills != null)
                            {
                                matchedSkillsList = parsedMatchedSkills;
                            }
                        }
                        catch
                        {
                            matchedSkillsList = new List<string>();
                        }
                    }

                    if (string.IsNullOrWhiteSpace(application.missingSkills) == false)
                    {
                        try
                        {
                            var parsedMissingSkills = JsonSerializer.Deserialize<List<string>>(
                                application.missingSkills
                            );

                            if (parsedMissingSkills != null)
                            {
                                missingSkillsList = parsedMissingSkills;
                            }
                        }
                        catch
                        {
                            missingSkillsList = new List<string>();
                        }
                    }

                    string aiStatus = "Processing";

                    if (application.hasAiEvaluation == true)
                    {
                        if (application.classification == "AI_ERROR")
                        {
                            aiStatus = "Failed";
                        }
                        else
                        {
                            aiStatus = "Completed";
                        }
                    }

                    string classification = "Chưa phân loại";

                    if (string.IsNullOrWhiteSpace(application.classification) == false)
                    {
                        classification = application.classification;
                    }

                    schedulesByApplicationId.TryGetValue(application.id, out var schedule);
                    rejectionByApplicationId.TryGetValue(application.id, out var rejectionFeedback);

                    var applicationItem = new
                    {
                        id = application.id,
                        applicationId = application.id,
                        candidateId = application.candidateId,
                        jobId = application.jobId,
                        cvId = application.cvId,
                        cvUrl = application.cvUrl,
                        jobTitle = application.jobTitle,
                        status = application.status,
                        appliedAt = application.appliedAt,
                        hasAiEvaluation = application.hasAiEvaluation,
                        aiAnalysisComplete = application.hasAiEvaluation
                            && HasCompleteDetailedAnalysis(application.aiReason),
                        aiStatus = aiStatus,
                        aiScore = application.aiScore,
                        aiReason = application.aiReason,
                        matchedSkills = matchedSkillsList,
                        missingSkills = missingSkillsList,
                        classification = NormalizeClassification(classification),
                        criteriaResults = criteriaResults,
                        interviewSchedule = schedule != null ? new {
                            interviewDate = schedule.InterviewDate,
                            format = schedule.Format,
                            locationOrLink = schedule.LocationOrLink,
                            meetingId = schedule.MeetingID,
                            passcode = schedule.Passcode,
                            notes = schedule.Notes
                        } : null,
                        rejectionFeedback
                    };

                    applications.Add(applicationItem);
                }

                return (true, "Lấy dữ liệu thành công", applications);
            }
            catch (Exception ex)
            {
                return (false, "Lỗi khi lấy lịch sử ứng tuyển: " + ex.Message, null);
            }
        }

    }
}
