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
        public async Task<(bool IsSuccess, string Message, object Data)> RejectApplicationAsync(
            string applicationId,
            RejectApplicationRequest request,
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

                if (request == null)
                {
                    return (false, "Dữ liệu từ chối hồ sơ không hợp lệ.", null);
                }

                if (string.IsNullOrWhiteSpace(request.ReasonType) == true)
                {
                    return (false, "Vui lòng chọn lý do từ chối hồ sơ.", null);
                }

                string reasonType = request.ReasonType.Trim();
                string note = "";

                if (string.IsNullOrWhiteSpace(request.Note) == false)
                {
                    note = request.Note.Trim();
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
                    return (false, "Bạn không có quyền từ chối hồ sơ ứng tuyển này.", null);
                }

                var applicationCv = await _context.CandidateCVs
                    .FirstOrDefaultAsync(cvItem => cvItem.CVID == application.CVID);

                if (applicationCv == null)
                {
                    return (false, "Không tìm thấy CV của hồ sơ ứng tuyển.", null);
                }

                var candidate = await _context.Candidates
                    .FirstOrDefaultAsync(candidateItem => candidateItem.CandidateID == applicationCv.CandidateID);

                if (candidate == null)
                {
                    return (false, "Không tìm thấy thông tin ứng viên.", null);
                }

                var candidateAccount = await _context.Accounts
                    .FirstOrDefaultAsync(accountItem => accountItem.AccountID == candidate.AccountID);

                var latestCv = await _context.CandidateCVs
                    .Where(cvItem => cvItem.CandidateID == candidate.CandidateID)
                    .OrderByDescending(cvItem => cvItem.CreatedAt)
                    .FirstOrDefaultAsync();

                var aiEvaluation = await _context.AIEvaluations
                    .FirstOrDefaultAsync(aiItem => aiItem.ApplicationID == application.ApplicationID);

                string jobTitle = "Chưa cập nhật";

                var position = await _context.Positions
                    .FirstOrDefaultAsync(positionItem => positionItem.PositionID == job.PositionID);

                if (position != null)
                {
                    jobTitle = position.PositionName;
                }

                string previousStatus = application.Status;
                application.Status = ApplicationStatuses.Rejected;

                var existingSchedules = await _context.InterviewSchedules
                    .Where(s => s.ApplicationID == application.ApplicationID)
                    .ToListAsync();
                if (existingSchedules.Count > 0)
                {
                    _context.InterviewSchedules.RemoveRange(existingSchedules);
                }

                if (!string.Equals(previousStatus, ApplicationStatuses.Rejected, StringComparison.Ordinal))
                {
                    _context.ApplicationStatusHistories.Add(new ApplicationStatusHistory
                    {
                        ApplicationID = application.ApplicationID,
                        FromStatus = previousStatus,
                        ToStatus = ApplicationStatuses.Rejected,
                        ChangedAtUtc = DateTime.UtcNow,
                        ChangedByAccountID = accountId,
                        Source = "RecruiterRejected"
                    });
                }

                string poolOwnerRecruiterId = !string.IsNullOrWhiteSpace(recruiter.RecruiterID)
                    ? recruiter.RecruiterID
                    : job.RecruiterID;

                var talentPoolCandidate = await _context.TalentPoolCandidates
                    .FirstOrDefaultAsync(poolItem =>
                        poolItem.CandidateID == candidate.CandidateID
                        && poolItem.RecruiterID == poolOwnerRecruiterId);

                if (talentPoolCandidate == null)
                {
                    talentPoolCandidate = new TalentPoolCandidate();
                    talentPoolCandidate.CandidateID = candidate.CandidateID;
                    talentPoolCandidate.RecruiterID = poolOwnerRecruiterId;
                    await _context.TalentPoolCandidates.AddAsync(talentPoolCandidate);
                }

                talentPoolCandidate.LatestCVID = latestCv != null ? latestCv.CVID : null;
                talentPoolCandidate.FullName = candidate.FullName;

                if (candidateAccount != null)
                {
                    talentPoolCandidate.Email = candidateAccount.Email;
                }
                else
                {
                    talentPoolCandidate.Email = "";
                }

                talentPoolCandidate.Phone = candidate.Phone;

                var highlightSkills = new List<string>();

                AddSkillsFromJson(highlightSkills, applicationCv.CVExtractedSkills);

                if (latestCv != null)
                {
                    AddSkillsFromJson(highlightSkills, latestCv.CVExtractedSkills);
                }

                if (aiEvaluation != null)
                {
                    AddSkillsFromJson(highlightSkills, aiEvaluation.MatchedSkills);
                }

                talentPoolCandidate.HighlightSkillsJson = JsonSerializer.Serialize(
                    highlightSkills,
                    new JsonSerializerOptions
                    {
                        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
                    }
                );

                if (aiEvaluation != null)
                {
                    int fitScore = Convert.ToInt32(Math.Round(aiEvaluation.FitScore));

                    if (fitScore > talentPoolCandidate.HighestAiScore)
                    {
                        talentPoolCandidate.HighestAiScore = fitScore;
                        talentPoolCandidate.HighestScoreJobTitle = jobTitle;
                    }
                }

                talentPoolCandidate.CurrentAvailabilityStatus = "Available";
                talentPoolCandidate.LastAppliedAt = application.AppliedAt;
                talentPoolCandidate.LastUpdatedAt = DateTime.Now;
                talentPoolCandidate.Source = "Rejected";
                talentPoolCandidate.IsActive = true;

                string interactionContent = "Lý do từ chối: " + reasonType;

                if (string.IsNullOrWhiteSpace(note) == false)
                {
                    interactionContent = interactionContent + "\nGhi chú: " + note;
                }

                var interaction = new TalentPoolInteraction();
                interaction.TalentPoolCandidateID = talentPoolCandidate.TalentPoolCandidateID;
                interaction.ApplicationID = application.ApplicationID;
                interaction.JobID = application.JobID;
                interaction.Type = "Rejected";
                interaction.Title = "HR từ chối hồ sơ và đưa vào Talent Pool";
                interaction.Content = interactionContent;

                if (aiEvaluation != null)
                {
                    interaction.AiScore = Convert.ToInt32(Math.Round(aiEvaluation.FitScore));
                }

                interaction.StatusSnapshot = ApplicationStatuses.Rejected;
                interaction.CreatedByRecruiterID = recruiter.RecruiterID;
                interaction.CreatedAt = DateTime.Now;

                await _context.TalentPoolInteractions.AddAsync(interaction);

                await _context.SaveChangesAsync();

                // Trigger notification to candidate
                try
                {
                    await _notificationService.CreateNotificationAsync(
                        candidate.AccountID,
                        "Hồ sơ chưa phù hợp",
                        $"Đơn ứng tuyển vị trí {jobTitle} của bạn đã bị từ chối với lý do: {reasonType}",
                        "/my-applications"
                    );
                }
                catch (Exception ex)
                {
                    Console.WriteLine("Lỗi gửi thông báo từ chối: " + ex.Message);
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
                    status = application.Status,
                    talentPoolCandidateId = talentPoolCandidate.TalentPoolCandidateID,
                    reasonType = reasonType
                };

                return (true, "Đã từ chối hồ sơ và đưa ứng viên vào Talent Pool.", dataToReturn);
            }
            catch (Exception ex)
            {
                return (false, "Lỗi khi từ chối hồ sơ: " + ex.Message, null);
            }
        }

    }
}
