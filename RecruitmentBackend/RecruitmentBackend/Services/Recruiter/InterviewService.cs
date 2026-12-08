using Microsoft.EntityFrameworkCore;
using RecruitmentBackend.Data;
using RecruitmentBackend.DTOs.Requests;
using RecruitmentBackend.Interfaces;
using RecruitmentBackend.Models;
using RecruitmentBackend.Constants;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;

namespace RecruitmentBackend.Services
{
    public class InterviewService
    {
        private readonly AppDbContext _context;
        private readonly NotificationService _notificationService;

        public InterviewService(AppDbContext context, NotificationService notificationService)
        {
            _context = context;
            _notificationService = notificationService;
        }

        public async Task<(bool IsSuccess, string Message, object Data)> ScheduleInterviewAsync(
            string applicationId,
            ScheduleInterviewRequest request,
            ClaimsPrincipal user)
        {
            try
            {
                string accountId = user.FindFirst(ClaimTypes.NameIdentifier)?.Value;

                if (string.IsNullOrWhiteSpace(accountId))
                {
                    return (false, "Không xác định được tài khoản đang đăng nhập.", null);
                }

                var recruiter = await RecruiterProfileHelper.EnsureRecruiterAsync(_context, accountId);

                if (recruiter == null)
                {
                    return (false, "Không tìm thấy thông tin Nhà tuyển dụng.", null);
                }

                var application = await _context.Applications
                    .Include(a => a.CandidateCV)
                    .Include(a => a.AIEvaluation)
                    .FirstOrDefaultAsync(a => a.ApplicationID == applicationId);

                if (application == null)
                {
                    return (false, "Không tìm thấy hồ sơ ứng tuyển.", null);
                }

                var job = await _context.JobPostings
                    .FirstOrDefaultAsync(j => j.JobID == application.JobID);

                if (job == null)
                {
                    return (false, "Không tìm thấy tin tuyển dụng của hồ sơ này.", null);
                }

                if (!await CanRecruiterAccessJobAsync(recruiter.RecruiterID, job))
                {
                    return (false, "Bạn không có quyền cập nhật hồ sơ ứng tuyển này.", null);
                }

                // Cập nhật trạng thái sang "Interview"
                string previousStatus = application.Status;
                application.Status = ApplicationStatuses.Interview;
                if (!string.Equals(previousStatus, ApplicationStatuses.Interview, StringComparison.Ordinal))
                {
                    _context.ApplicationStatusHistories.Add(new ApplicationStatusHistory
                    {
                        ApplicationID = application.ApplicationID,
                        FromStatus = previousStatus,
                        ToStatus = ApplicationStatuses.Interview,
                        ChangedAtUtc = DateTime.UtcNow,
                        ChangedByAccountID = accountId,
                        Source = "InterviewScheduled"
                    });
                }

                // Tạo hoặc cập nhật lịch phỏng vấn
                var schedule = await _context.InterviewSchedules
                    .FirstOrDefaultAsync(s => s.ApplicationID == applicationId);

                if (schedule == null)
                {
                    schedule = new InterviewSchedule
                    {
                        ApplicationID = applicationId,
                        InterviewDate = request.InterviewDate,
                        Format = request.Format,
                        LocationOrLink = request.LocationOrLink,
                        MeetingID = request.MeetingID,
                        Passcode = request.Passcode,
                        Notes = request.Notes
                    };
                    _context.InterviewSchedules.Add(schedule);
                }
                else
                {
                    schedule.InterviewDate = request.InterviewDate;
                    schedule.Format = request.Format;
                    schedule.LocationOrLink = request.LocationOrLink;
                    schedule.MeetingID = request.MeetingID;
                    schedule.Passcode = request.Passcode;
                    schedule.Notes = request.Notes;
                }

                await _context.SaveChangesAsync();

                // Trigger notification to candidate
                try
                {
                    var candidate = await _context.Candidates.FindAsync(application.CandidateCV.CandidateID);
                    if (candidate != null)
                    {
                        string positionName = "Chưa cập nhật";
                        if (job != null)
                        {
                            var position = await _context.Positions.FindAsync(job.PositionID);
                            if (position != null) positionName = position.PositionName;
                        }

                        await _notificationService.CreateNotificationAsync(
                            candidate.AccountID,
                            "Lịch hẹn phỏng vấn mới",
                            $"Nhà tuyển dụng đã lên lịch phỏng vấn cho vị trí {positionName} lúc {request.InterviewDate.ToString("dd/MM/yyyy HH:mm")}",
                            "/my-applications"
                        );
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine("Lỗi gửi thông báo lịch phỏng vấn: " + ex.Message);
                }

                var dataToReturn = new
                {
                    applicationId = application.ApplicationID,
                    status = application.Status,
                    schedule = new
                    {
                        scheduleId = schedule.ScheduleID,
                        interviewDate = schedule.InterviewDate,
                        format = schedule.Format,
                        locationOrLink = schedule.LocationOrLink,
                        notes = schedule.Notes
                    }
                };

                return (true, "Lập lịch phỏng vấn và tạo thông báo thành công. Vui lòng gửi email mời ở bước tiếp theo.", dataToReturn);
            }
            catch (Exception ex)
            {
                return (false, "Lỗi khi lập lịch phỏng vấn: " + ex.Message, null);
            }
        }

        public async Task<(bool IsSuccess, string Message, object Data)> GetInterviewScheduleAsync(
            string applicationId,
            ClaimsPrincipal user)
        {
            try
            {
                string accountId = user.FindFirst(ClaimTypes.NameIdentifier)?.Value;

                if (string.IsNullOrWhiteSpace(accountId))
                {
                    return (false, "Không xác định được tài khoản đang đăng nhập.", null);
                }

                bool isAdmin = user.IsInRole("Admin");
                if (!isAdmin)
                {
                    string? callerRecruiterId = await _context.Recruiters
                        .AsNoTracking()
                        .Where(r => r.AccountID == accountId)
                        .Select(r => r.RecruiterID)
                        .FirstOrDefaultAsync();

                    var callerBranchIds = string.IsNullOrWhiteSpace(callerRecruiterId)
                        ? new List<string>()
                        : await _context.RecruiterBranches
                            .AsNoTracking()
                            .Where(rb => rb.RecruiterID == callerRecruiterId)
                            .Select(rb => rb.BranchID)
                            .ToListAsync();

                    bool canAccess = await (
                        from application in _context.Applications.AsNoTracking()
                        join cv in _context.CandidateCVs.AsNoTracking() on application.CVID equals cv.CVID
                        join candidate in _context.Candidates.AsNoTracking() on cv.CandidateID equals candidate.CandidateID
                        join job in _context.JobPostings.AsNoTracking() on application.JobID equals job.JobID
                        where application.ApplicationID == applicationId &&
                              (candidate.AccountID == accountId ||
                               (!string.IsNullOrWhiteSpace(callerRecruiterId) &&
                                (job.RecruiterID == callerRecruiterId ||
                                 (job.BranchID != null && callerBranchIds.Contains(job.BranchID)))))
                        select application.ApplicationID
                    ).AnyAsync();

                    if (!canAccess)
                    {
                        return (false, "Bạn không có quyền xem lịch phỏng vấn của hồ sơ này.", null);
                    }
                }

                var schedule = await _context.InterviewSchedules
                    .AsNoTracking()
                    .FirstOrDefaultAsync(s => s.ApplicationID == applicationId);

                if (schedule == null)
                {
                    return (false, "Hồ sơ này chưa được lập lịch phỏng vấn.", null);
                }

                var dataToReturn = new
                {
                    scheduleId = schedule.ScheduleID,
                    applicationId = schedule.ApplicationID,
                    interviewDate = schedule.InterviewDate,
                    format = schedule.Format,
                    locationOrLink = schedule.LocationOrLink,
                    meetingId = schedule.MeetingID,
                    passcode = schedule.Passcode,
                    notes = schedule.Notes,
                    createdAt = schedule.CreatedAt
                };

                return (true, "Lấy lịch phỏng vấn thành công.", dataToReturn);
            }
            catch (Exception ex)
            {
                return (false, "Lỗi khi lấy lịch phỏng vấn: " + ex.Message, null);
            }
        }

        public async Task<(bool IsSuccess, string Message, object Data)> GetHrInterviewSchedulesAsync(ClaimsPrincipal user)
        {
            try
            {
                string accountId = user.FindFirst(ClaimTypes.NameIdentifier)?.Value;

                if (string.IsNullOrWhiteSpace(accountId))
                {
                    return (false, "Không xác định được tài khoản đang đăng nhập.", null);
                }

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

                var listToReturn = await (
                    from s in _context.InterviewSchedules.AsNoTracking()
                    join app in _context.Applications.AsNoTracking() on s.ApplicationID equals app.ApplicationID
                    join job in _context.JobPostings.AsNoTracking() on app.JobID equals job.JobID
                    join cv in _context.CandidateCVs.AsNoTracking() on app.CVID equals cv.CVID
                    join cand in _context.Candidates.AsNoTracking() on cv.CandidateID equals cand.CandidateID into candJoin
                    from cand in candJoin.DefaultIfEmpty()
                    join acc in _context.Accounts.AsNoTracking() on cand.AccountID equals acc.AccountID into accJoin
                    from acc in accJoin.DefaultIfEmpty()
                    join pos in _context.Positions.AsNoTracking() on job.PositionID equals pos.PositionID into posJoin
                    from pos in posJoin.DefaultIfEmpty()
                    join eval in _context.AIEvaluations.AsNoTracking() on app.ApplicationID equals eval.ApplicationID into evalJoin
                    from eval in evalJoin.DefaultIfEmpty()
                    where (job.RecruiterID == recruiter.RecruiterID || string.IsNullOrEmpty(job.RecruiterID) || (job.BranchID != null && branchIds.Contains(job.BranchID)))
                          && app.Status != ApplicationStatuses.Rejected
                          && app.Status != ApplicationStatuses.Withdrawn
                    orderby s.InterviewDate
                    select new
                    {
                        scheduleId = s.ScheduleID,
                        applicationId = s.ApplicationID,
                        interviewDate = s.InterviewDate,
                        format = s.Format,
                        locationOrLink = s.LocationOrLink,
                        meetingId = s.MeetingID,
                        passcode = s.Passcode,
                        notes = s.Notes,
                        candidateName = cand != null ? cand.FullName : "Chưa rõ",
                        jobTitle = pos != null ? pos.PositionName : "Chưa rõ",
                        appliedAt = app.AppliedAt,
                        aiScore = eval != null ? eval.FitScore : 0,
                        classification = eval != null && !string.IsNullOrEmpty(eval.Classification) ? eval.Classification : "Chưa đánh giá",
                        recipientEmail = acc != null ? acc.Email : ""
                    }
                ).ToListAsync();

                return (true, "Lấy danh sách lịch phỏng vấn thành công.", listToReturn);
            }
            catch (Exception ex)
            {
                return (false, "Lỗi khi lấy danh sách lịch phỏng vấn: " + ex.Message, null);
            }
        }

        public async Task<(bool IsSuccess, string Message, object Data)> CancelInterviewScheduleAsync(string applicationId, ClaimsPrincipal user)
        {
            try
            {
                string accountId = user.FindFirst(ClaimTypes.NameIdentifier)?.Value;

                if (string.IsNullOrWhiteSpace(accountId))
                {
                    return (false, "Không xác định được tài khoản đang đăng nhập.", null);
                }

                var recruiter = await RecruiterProfileHelper.EnsureRecruiterAsync(_context, accountId);

                if (recruiter == null)
                {
                    return (false, "Không tìm thấy thông tin Nhà tuyển dụng.", null);
                }

                var application = await _context.Applications
                    .Include(a => a.JobPosting)
                    .FirstOrDefaultAsync(a => a.ApplicationID == applicationId);

                if (application == null)
                {
                    return (false, "Không tìm thấy đơn ứng tuyển.", null);
                }

                if (!await CanRecruiterAccessJobAsync(recruiter.RecruiterID, application.JobPosting))
                {
                    return (false, "Bạn không có quyền hủy lịch phỏng vấn của đơn ứng tuyển này.", null);
                }

                var schedule = await _context.InterviewSchedules
                    .FirstOrDefaultAsync(s => s.ApplicationID == applicationId);

                if (schedule == null)
                {
                    return (false, "Đơn ứng tuyển này không có lịch phỏng vấn để hủy.", null);
                }

                _context.InterviewSchedules.Remove(schedule);
                string previousStatus = application.Status;
                application.Status = ApplicationStatuses.Reviewing;
                if (!string.Equals(previousStatus, ApplicationStatuses.Reviewing, StringComparison.Ordinal))
                {
                    _context.ApplicationStatusHistories.Add(new ApplicationStatusHistory
                    {
                        ApplicationID = application.ApplicationID,
                        FromStatus = previousStatus,
                        ToStatus = ApplicationStatuses.Reviewing,
                        ChangedAtUtc = DateTime.UtcNow,
                        ChangedByAccountID = accountId,
                        Source = "InterviewCancelled"
                    });
                }

                await _context.SaveChangesAsync();

                // Trigger notification to candidate
                try
                {
                    var cv = await _context.CandidateCVs.FindAsync(application.CVID);
                    if (cv != null)
                    {
                        var candidate = await _context.Candidates.FindAsync(cv.CandidateID);
                        if (candidate != null)
                        {
                            string positionName = "Chưa cập nhật";
                            var position = await _context.Positions.FindAsync(application.JobPosting.PositionID);
                            if (position != null) positionName = position.PositionName;

                            await _notificationService.CreateNotificationAsync(
                                candidate.AccountID,
                                "Lịch phỏng vấn đã bị hủy",
                                $"Lịch hẹn phỏng vấn cho vị trí {positionName} đã bị nhà tuyển dụng hủy.",
                                "/my-applications"
                            );
                        }
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine("Lỗi gửi thông báo hủy lịch: " + ex.Message);
                }

                return (true, "Đã hủy lịch phỏng vấn và đưa hồ sơ về trạng thái xem xét thành công.", null);
            }
            catch (Exception ex)
            {
                return (false, "Lỗi khi hủy lịch phỏng vấn: " + ex.Message, null);
            }
        }

        private async Task<bool> CanRecruiterAccessJobAsync(string recruiterId, JobPosting? job)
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
    }
}
