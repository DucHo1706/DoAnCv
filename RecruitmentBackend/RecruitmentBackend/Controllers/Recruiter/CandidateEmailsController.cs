using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using RecruitmentBackend.DTOs.Requests;
using RecruitmentBackend.Interfaces;
using RecruitmentBackend.Services;
using RecruitmentBackend.Data;
using RecruitmentBackend.Models;
using System.Security.Claims;
using System;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Linq;

namespace RecruitmentBackend.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize(Roles = "Recruiter")]
    public class CandidateEmailsController : ControllerBase
    {
        private readonly IEmailSenderService _emailSenderService;
        private readonly CandidateEmailAiService _candidateEmailAiService;
        private readonly AppDbContext _context;
        private readonly IAuthorizationService _authorizationService;

        public CandidateEmailsController(
            IEmailSenderService emailSenderService,
            CandidateEmailAiService candidateEmailAiService,
            AppDbContext context,
            IAuthorizationService authorizationService)
        {
            _emailSenderService = emailSenderService;
            _candidateEmailAiService = candidateEmailAiService;
            _context = context;
            _authorizationService = authorizationService;
        }

        [HttpPost("generate")]
        public async Task<IActionResult> GenerateCandidateEmail(
            [FromBody] GenerateCandidateEmailRequest request)
        {
            if (request == null)
            {
                return BadRequest(new
                {
                    message = "Dữ liệu yêu cầu AI soạn email không hợp lệ."
                });
            }

            (bool isSuccess, string message, var data) =
                await _candidateEmailAiService.GenerateEmailAsync(request);

            if (isSuccess == false)
            {
                return BadRequest(new
                {
                    message = message
                });
            }

            return Ok(new
            {
                message = message,
                subject = data?.Subject,
                body = data?.Body,
                source = data?.Source
            });
        }

        [HttpPost("send")]
        [RequestSizeLimit(25 * 1024 * 1024)]
        public async Task<IActionResult> SendCandidateEmail(
            [FromForm] SendCandidateEmailRequest request)
        {
            if (request == null)
            {
                return BadRequest(new
                {
                    message = "Dữ liệu gửi email không hợp lệ."
                });
            }

            if (string.IsNullOrWhiteSpace(request.ToEmail))
            {
                return BadRequest(new
                {
                    message = "Email người nhận không được để trống."
                });
            }

            if (string.IsNullOrWhiteSpace(request.Subject))
            {
                return BadRequest(new
                {
                    message = "Tiêu đề email không được để trống."
                });
            }

            if (string.IsNullOrWhiteSpace(request.Body))
            {
                return BadRequest(new
                {
                    message = "Nội dung email không được để trống."
                });
            }

            Application? targetApplication = null;
            if (!string.IsNullOrWhiteSpace(request.ApplicationId))
            {
                targetApplication = await _context.Applications
                    .Include(a => a.CandidateCV)
                    .Include(a => a.JobPosting)
                    .FirstOrDefaultAsync(a => a.ApplicationID == request.ApplicationId);

                if (targetApplication == null || targetApplication.JobPosting == null)
                {
                    return NotFound(new { message = "Không tìm thấy hồ sơ ứng tuyển tương ứng." });
                }

                var authResult = await _authorizationService.AuthorizeAsync(User, targetApplication.JobPosting, "JobAccess");
                if (!authResult.Succeeded)
                {
                    return Forbid();
                }
            }

            (bool isSuccess, string message) = await _emailSenderService.SendEmailAsync(
                request.ToEmail,
                request.Subject,
                request.Body,
                request.CcEmail,
                request.IsHtml,
                request.Attachments);

            if (isSuccess == false)
            {
                return BadRequest(new
                {
                    message = message
                });
            }

            // Log email to database
            try
            {
                string? senderAccountId = User.FindFirstValue(ClaimTypes.NameIdentifier);
                string? senderRecruiterId = string.IsNullOrWhiteSpace(senderAccountId)
                    ? null
                    : await _context.Recruiters
                        .AsNoTracking()
                        .Where(r => r.AccountID == senderAccountId)
                        .Select(r => r.RecruiterID)
                        .FirstOrDefaultAsync();

                var log = new EmailLog
                {
                    RecruiterID = senderRecruiterId,
                    RecipientEmail = request.ToEmail,
                    Subject = request.Subject,
                    Body = request.Body,
                    SentAt = DateTime.UtcNow
                };

                if (targetApplication != null)
                {
                    log.ApplicationID = targetApplication.ApplicationID;
                    log.JobID = targetApplication.JobID;
                    log.CandidateID = targetApplication.CandidateCV?.CandidateID;

                    if (!string.IsNullOrWhiteSpace(log.CandidateID))
                    {
                        var candidate = await _context.Candidates
                            .AsNoTracking()
                            .FirstOrDefaultAsync(c => c.CandidateID == log.CandidateID);
                        if (candidate != null)
                        {
                            log.CandidateName = candidate.FullName;
                        }
                    }

                    var job = targetApplication.JobPosting;
                    if (job != null)
                    {
                        var position = await _context.Positions
                            .AsNoTracking()
                            .FirstOrDefaultAsync(p => p.PositionID == job.PositionID);
                        if (position != null)
                        {
                            log.JobTitle = position.PositionName;
                        }

                        var category = await _context.Categories
                            .AsNoTracking()
                            .FirstOrDefaultAsync(c => c.CategoryID == job.CategoryID);
                        if (category != null)
                        {
                            log.CategoryName = category.Name;
                        }
                    }
                }

                if (string.IsNullOrEmpty(log.CandidateName) || string.IsNullOrEmpty(log.CandidateID))
                {
                    var candidate = await _context.Candidates
                        .AsNoTracking()
                        .FirstOrDefaultAsync(c => c.Account.Email == request.ToEmail);
                    if (candidate != null)
                    {
                        if (string.IsNullOrEmpty(log.CandidateID))
                        {
                            log.CandidateID = candidate.CandidateID;
                        }
                        if (string.IsNullOrEmpty(log.CandidateName))
                        {
                            log.CandidateName = candidate.FullName;
                        }
                    }
                    else if (string.IsNullOrEmpty(log.CandidateName))
                    {
                        log.CandidateName = request.ToEmail;
                    }
                }

                _context.EmailLogs.Add(log);
                await _context.SaveChangesAsync();
            }
            catch (Exception ex)
            {
                Console.WriteLine("Error logging email: " + ex.Message);
            }

            return Ok(new
            {
                message = message
            });
        }

        [HttpGet("hr/logs")]
        [Authorize(Roles = "Recruiter")]
        public async Task<IActionResult> GetHrEmailLogs()
        {
            try
            {
                string? accountId = User.FindFirstValue(ClaimTypes.NameIdentifier);
                if (string.IsNullOrWhiteSpace(accountId))
                {
                    return Unauthorized(new { message = "Không xác định được tài khoản đang đăng nhập." });
                }

                string? recruiterId = await _context.Recruiters
                    .AsNoTracking()
                    .Where(r => r.AccountID == accountId)
                    .Select(r => r.RecruiterID)
                    .FirstOrDefaultAsync();

                if (string.IsNullOrWhiteSpace(recruiterId))
                {
                    return Ok(new List<EmailLog>());
                }

                var branchIds = await _context.RecruiterBranches
                    .AsNoTracking()
                    .Where(rb => rb.RecruiterID == recruiterId)
                    .Select(rb => rb.BranchID)
                    .ToListAsync();

                var accessibleJobIds = await _context.JobPostings
                    .AsNoTracking()
                    .Where(j => j.RecruiterID == recruiterId ||
                                (j.BranchID != null && branchIds.Contains(j.BranchID)))
                    .Select(j => j.JobID)
                    .ToListAsync();

                var logs = await _context.EmailLogs
                    .AsNoTracking()
                    .Where(l => l.RecruiterID == recruiterId || (l.JobID != null && accessibleJobIds.Contains(l.JobID)))
                    .OrderByDescending(l => l.SentAt)
                    .ToListAsync();
                return Ok(logs);
            }
            catch (Exception)
            {
                return StatusCode(500, new { message = "Lỗi khi lấy danh sách nhật ký gửi email." });
            }
        }
    }
}
