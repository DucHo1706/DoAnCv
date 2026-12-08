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
        public async Task<(bool IsSuccess, string Message, object Data)> GetHrApplicationsAsync(
            ClaimsPrincipal user,
            bool includeAiDetails = true,
            string? applicationId = null,
            string? jobId = null)
        {
            try
            {
                string accountId = user.FindFirst(ClaimTypes.NameIdentifier)?.Value;

                var recruiter = await RecruiterProfileHelper.EnsureRecruiterAsync(_context, accountId);

                if (recruiter == null)
                {
                    return (false, "Không tìm thấy thông tin Nhà tuyển dụng.", null);
                }

                var branchIds = await _context.RecruiterBranches
                    .AsNoTracking()
                    .Where(rb => rb.RecruiterID == recruiter.RecruiterID)
                    .Select(rb => rb.BranchID)
                    .ToListAsync();

                var rawApplications = await (
                    from app in _context.Applications.AsNoTracking()
                    join job in _context.JobPostings.AsNoTracking() on app.JobID equals job.JobID
                     where (job.RecruiterID == recruiter.RecruiterID || string.IsNullOrEmpty(job.RecruiterID) || branchIds.Contains(job.BranchID))
                         && (applicationId == null || app.ApplicationID == applicationId)
                         && (jobId == null || app.JobID == jobId)
                    join cv in _context.CandidateCVs.AsNoTracking() on app.CVID equals cv.CVID
                    join cand in _context.Candidates.AsNoTracking() on cv.CandidateID equals cand.CandidateID
                    join acc in _context.Accounts.AsNoTracking() on cand.AccountID equals acc.AccountID
                    join ai in _context.AIEvaluations.AsNoTracking() on app.ApplicationID equals ai.ApplicationID into aiGrp
                    from ai in aiGrp.DefaultIfEmpty()
                    join pos in _context.Positions.AsNoTracking() on job.PositionID equals pos.PositionID into posGrp
                    from pos in posGrp.DefaultIfEmpty()
                    orderby ai != null ? ai.FitScore : 0m descending
                    select new
                    {
                        id = app.ApplicationID,
                        candidateId = cand.CandidateID,
                        jobId = job.JobID,
                        jobTitle = pos != null ? pos.PositionName : "Chưa cập nhật",
                        candidateName = cand.FullName,
                        email = acc.Email,
                        accountEmail = acc.Email,
                        cvEmail = cv.ExtractedEmail,
                        cvPhone = cv.ExtractedPhone,
                        status = app.Status,
                        appliedAt = app.AppliedAt,
                        phone = cand.Phone,
                        cvUrl = cv.FilePath,
                        aiScore = ai != null ? ai.FitScore : 0,
                        aiReason = includeAiDetails && ai != null ? ai.Reason : null,
                        matchedSkills = includeAiDetails && ai != null ? ai.MatchedSkills : null,
                        missingSkills = includeAiDetails && ai != null ? ai.MissingSkills : null,
                        classification = ai != null ? ai.Classification : null,
                        criteriaResultsJson = includeAiDetails && ai != null ? ai.CriteriaResultsJson : null
                    }
                ).ToListAsync();

                var applications = new List<object>();

                var statusHistoryByAppId = new Dictionary<string, List<object>>();
                if (rawApplications.Count > 0 && (includeAiDetails || !string.IsNullOrWhiteSpace(applicationId)))
                {
                    var appIds = rawApplications.Select(a => a.id).ToList();
                    var historyRows = await (
                        from h in _context.ApplicationStatusHistories.AsNoTracking()
                        where appIds.Contains(h.ApplicationID)
                        join acc in _context.Accounts.AsNoTracking()
                            on h.ChangedByAccountID equals acc.AccountID into accGrp
                        from acc in accGrp.DefaultIfEmpty()
                        orderby h.ChangedAtUtc ascending
                        select new
                        {
                            h.ApplicationID,
                            id = h.ApplicationStatusHistoryID,
                            fromStatus = h.FromStatus,
                            toStatus = h.ToStatus,
                            changedAtUtc = h.ChangedAtUtc,
                            changedByAccountId = h.ChangedByAccountID,
                            changedByEmail = acc != null ? acc.Email : null,
                            source = h.Source
                        }
                    ).ToListAsync();

                    statusHistoryByAppId = historyRows
                        .GroupBy(h => h.ApplicationID)
                        .ToDictionary(
                            g => g.Key,
                            g => g.Select(h => (object)new
                            {
                                h.id,
                                h.fromStatus,
                                h.toStatus,
                                h.changedAtUtc,
                                h.changedByAccountId,
                                h.changedByEmail,
                                h.source
                            }).ToList()
                        );
                }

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

                    var applicationItem = new
                    {
                        id = application.id,
                        candidateId = application.candidateId,
                        jobId = application.jobId,
                        jobTitle = application.jobTitle,
                        candidateName = application.candidateName,
                        email = application.email,
                        accountEmail = application.accountEmail,
                        cvEmail = application.cvEmail,
                        cvPhone = application.cvPhone,
                        status = application.status,
                        appliedAt = application.appliedAt,
                        phone = application.phone,
                        cvUrl = application.cvUrl,
                        aiScore = application.aiScore,
                        aiReason = application.aiReason,
                        matchedSkills = matchedSkillsList,
                        missingSkills = missingSkillsList,
                        classification = NormalizeClassification(application.classification),
                        criteriaResults = criteriaResults,
                        statusHistory = statusHistoryByAppId.TryGetValue(application.id, out var history)
                            ? history
                            : new List<object>()
                    };

                    applications.Add(applicationItem);
                }

                return (true, "Lấy dữ liệu ứng tuyển của HR thành công", applications);
            }
            catch (Exception ex)
            {
                return (false, "Lỗi khi lấy danh sách ứng tuyển: " + ex.Message, null);
            }
        }

        public async Task<(bool IsSuccess, string Message, object Data)> UpdateApplicationStatusAsync(
            string applicationId,
            UpdateApplicationStatusRequest request,
            ClaimsPrincipal user)
        {
            try
            {
                string accountId = user.FindFirst(ClaimTypes.NameIdentifier)?.Value;

                if (string.IsNullOrWhiteSpace(accountId) == true)
                {
                    return (false, "Không xác định được tài khoản đang đăng nhập.", null);
                }

                var recruiter = await RecruiterProfileHelper.EnsureRecruiterAsync(_context, accountId);

                if (recruiter == null)
                {
                    return (false, "Không tìm thấy thông tin Nhà tuyển dụng.", null);
                }

                if (request == null || string.IsNullOrWhiteSpace(request.Status) == true)
                {
                    return (false, "Trạng thái hồ sơ không hợp lệ.", null);
                }

                string newStatus = request.Status.Trim();
                bool isValidStatus = ApplicationStatuses.AllStatuses.Contains(newStatus);

                if (isValidStatus == false)
                {
                    return (false, "Trạng thái hồ sơ không nằm trong danh sách cho phép.", null);
                }

                if (newStatus == ApplicationStatuses.Rejected)
                {
                    return (false, "Vui lòng dùng chức năng Từ chối hồ sơ kèm lý do ở bước tiếp theo.", null);
                }

                var application = await _context.Applications
                    .FirstOrDefaultAsync(applicationItem => applicationItem.ApplicationID == applicationId);

                if (application == null)
                {
                    return (false, "Không tìm thấy hồ sơ ứng tuyển.", null);
                }

                var job = await _context.JobPostings
                    .FirstOrDefaultAsync(jobItem => jobItem.JobID == application.JobID);

                if (job == null)
                {
                    return (false, "Không tìm thấy tin tuyển dụng của hồ sơ này.", null);
                }

                if (!await CanRecruiterAccessJobAsync(recruiter.RecruiterID, job))
                {
                    return (false, "Bạn không có quyền cập nhật hồ sơ ứng tuyển này.", null);
                }

                if (!ApplicationStatuses.CanTransition(application.Status, newStatus))
                {
                    return (false, $"Không thể chuyển trạng thái hồ sơ từ '{application.Status}' sang '{newStatus}'.", null);
                }

                if (application.Status == "Interview" && newStatus != "Interview")
                {
                    var schedule = await _context.InterviewSchedules
                        .FirstOrDefaultAsync(s => s.ApplicationID == applicationId);
                    if (schedule != null)
                    {
                        _context.InterviewSchedules.Remove(schedule);
                    }
                }

                string previousStatus = application.Status;
                application.Status = newStatus;

                if (!string.Equals(previousStatus, newStatus, StringComparison.Ordinal))
                {
                    _context.ApplicationStatusHistories.Add(new ApplicationStatusHistory
                    {
                        ApplicationID = application.ApplicationID,
                        FromStatus = previousStatus,
                        ToStatus = newStatus,
                        ChangedAtUtc = DateTime.UtcNow,
                        ChangedByAccountID = accountId,
                        Source = "RecruiterStatusUpdate"
                    });
                }

                await _context.SaveChangesAsync();

                // Trigger notification to candidate
                try
                {
                    var cv = await _context.CandidateCVs.FindAsync(application.CVID);
                    if (cv != null)
                    {
                        var candidateItem = await _context.Candidates.FindAsync(cv.CandidateID);
                        if (candidateItem != null)
                        {
                            string positionName = "Chưa cập nhật";
                            var position = await _context.Positions.FindAsync(job.PositionID);
                            if (position != null) positionName = position.PositionName;

                            string statusText = newStatus switch
                            {
                                "Reviewing" => "Äang xem xét",
                                "Interview" => "Lên lịch phỏng vấn",
                                "Shortlisted" => "Trúng tuyển vòng hồ sơ",
                                "Accepted" => "Đạt yêu cầu (Nhận việc)",
                                _ => newStatus
                            };

                            await _notificationService.CreateNotificationAsync(
                                candidateItem.AccountID,
                                "Cập nhật trạng thái hồ sơ",
                                $"Đơn ứng tuyển vị trí {positionName} của bạn đã chuyển sang trạng thái: {statusText}",
                                "/my-applications"
                            );
                        }
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine("Lỗi gửi thông báo đổi trạng thái: " + ex.Message);
                }

                // Phát SignalR thông báo
                try
                {
                    await _hubContext.Clients.Group(applicationId).SendAsync("ReceiveStatusUpdate", new { applicationId, status = application.Status });
                    var targetGroups = new System.Collections.Generic.HashSet<string>
                    {
                        RecruitmentBackend.Hubs.AIEvaluationHub.AdminUpdatesGroup
                    };
                    if (!string.IsNullOrWhiteSpace(application.JobPosting?.RecruiterID))
                    {
                        targetGroups.Add(RecruitmentBackend.Hubs.AIEvaluationHub.RecruiterGroup(application.JobPosting.RecruiterID));
                    }
                    if (!string.IsNullOrWhiteSpace(application.JobPosting?.BranchID))
                    {
                        targetGroups.Add(RecruitmentBackend.Hubs.AIEvaluationHub.BranchGroup(application.JobPosting.BranchID));
                    }

                    await _hubContext.Clients.Groups(targetGroups).SendAsync("ApplicationStatusChanged", new
                    {
                        applicationId,
                        jobId = application.JobID,
                        status = application.Status
                    });
                }
                catch {}

                var dataToReturn = new
                {
                    applicationId = application.ApplicationID,
                    status = application.Status
                };

                return (true, "Cập nhật trạng thái hồ sơ thành công.", dataToReturn);
            }
            catch (Exception ex)
            {
                return (false, "Lỗi khi cập nhật trạng thái hồ sơ: " + ex.Message, null);
            }
        }

        private async Task<bool> CanRecruiterAccessJobAsync(string recruiterId, JobPosting job)
        {
            if (string.IsNullOrWhiteSpace(recruiterId) || job == null)
            {
                return false;
            }

            if (job.RecruiterID == recruiterId || string.IsNullOrEmpty(job.RecruiterID))
            {
                return true;
            }

            if (string.IsNullOrWhiteSpace(job.BranchID))
            {
                return false;
            }

            return await _context.RecruiterBranches
                .AsNoTracking()
                .AnyAsync(rb => rb.RecruiterID == recruiterId && rb.BranchID == job.BranchID);
        }

        public async Task<(bool IsSuccess, string Message, object Data)> BulkUpdateApplicationStatusAsync(
            BulkUpdateApplicationStatusRequest request,
            ClaimsPrincipal user)
        {
            try
            {
                string? accountId = user.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                if (string.IsNullOrWhiteSpace(accountId))
                {
                    return (false, "Không xác định được tài khoản đang đăng nhập.", null);
                }

                var recruiter = await RecruiterProfileHelper.EnsureRecruiterAsync(_context, accountId);
                if (recruiter == null)
                {
                    return (false, "Không tìm thấy thông tin Nhà tuyển dụng.", null);
                }

                if (request == null || request.ApplicationIds == null || request.ApplicationIds.Count == 0)
                {
                    return (false, "Vui lòng chọn ít nhất một hồ sơ ứng tuyển.", null);
                }

                if (string.IsNullOrWhiteSpace(request.Status))
                {
                    return (false, "Trạng thái hồ sơ không hợp lệ.", null);
                }

                string newStatus = request.Status.Trim();
                if (string.Equals(newStatus, "Shortlisted", StringComparison.OrdinalIgnoreCase))
                {
                    newStatus = ApplicationStatuses.Reviewing;
                }

                if (!ApplicationStatuses.AllStatuses.Contains(newStatus))
                {
                    return (false, $"Trạng thái '{request.Status}' không nằm trong danh sách cho phép.", null);
                }

                var branchIds = await _context.RecruiterBranches
                    .AsNoTracking()
                    .Where(rb => rb.RecruiterID == recruiter.RecruiterID)
                    .Select(rb => rb.BranchID)
                    .ToListAsync();

                var distinctIds = request.ApplicationIds
                    .Where(id => !string.IsNullOrWhiteSpace(id))
                    .Select(id => id.Trim())
                    .Distinct()
                    .ToList();

                var apps = await _context.Applications
                    .Include(a => a.JobPosting)
                    .Where(a => distinctIds.Contains(a.ApplicationID))
                    .ToListAsync();

                var appById = apps.ToDictionary(a => a.ApplicationID);
                var updatedIds = new List<string>();
                var failedItems = new List<object>();

                foreach (var appId in distinctIds)
                {
                    if (!appById.TryGetValue(appId, out var application))
                    {
                        failedItems.Add(new { applicationId = appId, reason = "Không tìm thấy hồ sơ ứng tuyển." });
                        continue;
                    }

                    var job = application.JobPosting;
                    bool hasAccess = job != null && (
                        job.RecruiterID == recruiter.RecruiterID
                        || string.IsNullOrEmpty(job.RecruiterID)
                        || (!string.IsNullOrWhiteSpace(job.BranchID) && branchIds.Contains(job.BranchID)));

                    if (!hasAccess)
                    {
                        failedItems.Add(new { applicationId = appId, reason = "Bạn không có quyền cập nhật hồ sơ này." });
                        continue;
                    }

                    if (!ApplicationStatuses.CanTransition(application.Status, newStatus))
                    {
                        failedItems.Add(new { applicationId = appId, reason = $"Không thể chuyển từ '{application.Status}' sang '{newStatus}'." });
                        continue;
                    }

                    if ((application.Status == ApplicationStatuses.Interview && newStatus != ApplicationStatuses.Interview)
                        || newStatus == ApplicationStatuses.Rejected)
                    {
                        var existingSchedules = await _context.InterviewSchedules
                            .Where(s => s.ApplicationID == application.ApplicationID)
                            .ToListAsync();
                        if (existingSchedules.Count > 0)
                        {
                            _context.InterviewSchedules.RemoveRange(existingSchedules);
                        }
                    }

                    string previousStatus = application.Status;
                    application.Status = newStatus;

                    if (!string.Equals(previousStatus, newStatus, StringComparison.Ordinal))
                    {
                        _context.ApplicationStatusHistories.Add(new ApplicationStatusHistory
                        {
                            ApplicationID = application.ApplicationID,
                            FromStatus = previousStatus,
                            ToStatus = newStatus,
                            ChangedAtUtc = DateTime.UtcNow,
                            ChangedByAccountID = accountId,
                            Source = newStatus == ApplicationStatuses.Rejected
                                ? "RecruiterBulkRejected"
                                : "RecruiterBulkStatusUpdate"
                        });
                    }

                    updatedIds.Add(application.ApplicationID);
                }

                if (updatedIds.Count > 0)
                {
                    await _context.SaveChangesAsync();

                    // Broadcast SignalR updates (best-effort)
                    foreach (var updatedId in updatedIds)
                    {
                        if (!appById.TryGetValue(updatedId, out var app)) continue;
                        try
                        {
                            await _hubContext.Clients.Group(updatedId).SendAsync("ReceiveStatusUpdate", new { applicationId = updatedId, status = app.Status });
                            var targetGroups = new HashSet<string>
                            {
                                AIEvaluationHub.AdminUpdatesGroup
                            };
                            if (!string.IsNullOrWhiteSpace(app.JobPosting?.RecruiterID))
                            {
                                targetGroups.Add(AIEvaluationHub.RecruiterGroup(app.JobPosting.RecruiterID));
                            }
                            if (!string.IsNullOrWhiteSpace(app.JobPosting?.BranchID))
                            {
                                targetGroups.Add(AIEvaluationHub.BranchGroup(app.JobPosting.BranchID));
                            }
                            await _hubContext.Clients.Groups(targetGroups).SendAsync("ApplicationStatusChanged", new
                            {
                                applicationId = updatedId,
                                jobId = app.JobID,
                                status = app.Status
                            });
                        }
                        catch { }
                    }
                }

                string summaryMessage = failedItems.Count == 0
                    ? $"Đã cập nhật trạng thái thành công cho {updatedIds.Count} hồ sơ."
                    : $"Đã cập nhật {updatedIds.Count}/{distinctIds.Count} hồ sơ ({failedItems.Count} hồ sơ không thể chuyển trạng thái).";

                return (true, summaryMessage, new
                {
                    message = summaryMessage,
                    status = newStatus,
                    updatedCount = updatedIds.Count,
                    failedCount = failedItems.Count,
                    updatedIds,
                    failedItems
                });
            }
            catch (Exception ex)
            {
                return (false, "Lỗi khi cập nhật trạng thái hàng loạt: " + ex.Message, null);
            }
        }

    }
}
