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
        private readonly AppDbContext _context;
        private readonly IFileService _fileService;
        private readonly IServiceScopeFactory _serviceScopeFactory;
        private readonly IHubContext<AIEvaluationHub> _hubContext;
        private readonly NotificationService _notificationService;
        private readonly IAiService _aiService;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly IAiEvaluationQueue _aiEvaluationQueue;

        public ApplicationService(
            AppDbContext context,
            IFileService fileService,
            IServiceScopeFactory serviceScopeFactory,
            IHubContext<AIEvaluationHub> hubContext,
            NotificationService notificationService,
            IAiService aiService,
            IHttpClientFactory httpClientFactory,
            IAiEvaluationQueue aiEvaluationQueue)
        {
            _context = context;
            _fileService = fileService;
            _serviceScopeFactory = serviceScopeFactory;
            _hubContext = hubContext;
            _notificationService = notificationService;
            _aiService = aiService;
            _httpClientFactory = httpClientFactory;
            _aiEvaluationQueue = aiEvaluationQueue;
        }

        public async Task<(bool IsSuccess, string Message, object Data)> ApplyJobAsync(ApplyJobRequest request, ClaimsPrincipal user)
        {
            try
            {
                // 1. Lấy thông tin tài khoản đang đăng nhập
                string accountId = user.FindFirst(ClaimTypes.NameIdentifier)?.Value;

                if (string.IsNullOrWhiteSpace(accountId) == true)
                {
                    return (false, "Không xác định được tài khoản đang đăng nhập.", null);
                }

                // 2. Lấy thông tin ứng viên
                var candidate = await _context.Candidates
                    .AsNoTracking()
                    .FirstOrDefaultAsync(candidateItem => candidateItem.AccountID == accountId);

                if (candidate == null)
                {
                    return (false, "Không tìm thấy thông tin Ứng viên hợp lệ.", null);
                }

                // 3. Lấy thông tin tin tuyển dụng
                var job = await _context.JobPostings.FindAsync(request.JobId);

                if (job == null)
                {
                    return (false, "Công việc bạn ứng tuyển không tồn tại hoặc đã hết hạn.", null);
                }

                DateTime todayVietnam = JobLifecyclePolicy.TodayVietnam;
                if (job.Status != "Published")
                {
                    return (false, "Tin tuyển dụng hiện không mở nhận hồ sơ.", null);
                }

                if (job.StartDate.HasValue && job.StartDate.Value.Date > todayVietnam)
                {
                    return (false, $"Tin tuyển dụng sẽ bắt đầu nhận hồ sơ từ ngày {job.StartDate.Value:dd/MM/yyyy}.", null);
                }

                if (job.Deadline.Date < todayVietnam)
                {
                    return (false, $"Tin tuyển dụng đã hết hạn nhận hồ sơ từ ngày {job.Deadline:dd/MM/yyyy}.", null);
                }

                // 4. Kiểm tra ứng viên đã nộp CV cho tin tuyển dụng này chưa
                var candidateCvIds = await _context.CandidateCVs
                    .Where(candidateCv => candidateCv.CandidateID == candidate.CandidateID)
                    .Select(candidateCv => candidateCv.CVID)
                    .ToListAsync();

                if (candidateCvIds.Count > 0)
                {
                    var existingApplication = await _context.Applications
                        .FirstOrDefaultAsync(application =>
                            candidateCvIds.Contains(application.CVID) &&
                            application.JobID == request.JobId);

                    if (existingApplication != null)
                    {
                        var duplicateData = new
                        {
                            applicationId = existingApplication.ApplicationID,
                            jobId = existingApplication.JobID,
                            isDuplicate = true
                        };

                        return (
                            false,
                            "Hồ sơ của bạn cho vị trí này đã được ghi nhận vào hệ thống. Bạn có thể theo dõi tiến độ tại trang Lịch sử ứng tuyển.",
                            duplicateData
                        );
                    }
                }

                // 5. Kiểm tra tin tuyển dụng có tiêu chí đánh giá chưa
                var jobCriteria = await _context.JobCriteria
                    .Where(jobCriterion => jobCriterion.JobID == request.JobId && jobCriterion.IsActive)
                    .ToListAsync();

                if (jobCriteria == null || jobCriteria.Count == 0)
                {
                    return (false, "Tin tuyển dụng này chưa có tiêu chí đánh giá CV.", null);
                }

                // 6. Xử lý tải file CV hoặc dùng CV mặc định
                byte[] cvFileBytes;
                string originalFileName;
                string contentType;
                string cvUrl;
                CvBuilderDocument? sourceBuilderDocument = null;
                string? structuredCvText = null;

                var useStoredCv = request.UseDefaultCv || !string.IsNullOrWhiteSpace(request.SavedCvId);
                if (useStoredCv)
                {
                    CandidateCV? selectedStoredCv = null;
                    if (!string.IsNullOrWhiteSpace(request.SavedCvId))
                    {
                        selectedStoredCv = await _context.CandidateCVs.AsNoTracking()
                            .FirstOrDefaultAsync(item => item.CVID == request.SavedCvId && item.CandidateID == candidate.CandidateID);
                        if (selectedStoredCv == null || string.IsNullOrWhiteSpace(selectedStoredCv.FilePath))
                        {
                            return (false, "Không tìm thấy CV đã lưu hoặc bạn không có quyền sử dụng CV này.", null);
                        }
                    }

                    if (selectedStoredCv == null && string.IsNullOrEmpty(candidate.DefaultCvUrl))
                    {
                        return (false, "Bạn chưa tải lên CV mặc định trong hồ sơ cá nhân.", null);
                    }
                    cvUrl = selectedStoredCv?.FilePath ?? candidate.DefaultCvUrl!;
                    originalFileName = selectedStoredCv == null
                        ? CvFileNameHelper.GetDisplayName(candidate.DefaultCvName ?? cvUrl, "CV_MacDinh.pdf")
                        : CvFileNameHelper.GetDisplayName(cvUrl, "CV.pdf");
                    contentType = Path.GetExtension(originalFileName).ToLowerInvariant() switch
                    {
                        ".docx" => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
                        ".png" => "image/png",
                        ".jpg" or ".jpeg" => "image/jpeg",
                        ".webp" => "image/webp",
                        _ => "application/pdf"
                    };

                    // Trích xuất tên file nguyên bản
                    string fileNameOnly = Path.GetFileName(cvUrl);
                    if (cvUrl.StartsWith("http", StringComparison.OrdinalIgnoreCase))
                    {
                        try
                        {
                            var uri = new Uri(cvUrl);
                            fileNameOnly = Path.GetFileName(uri.AbsolutePath);
                        }
                        catch {}
                    }

                    // Ưu tiên đọc file từ đĩa cục bộ (Hoạt động cả trên Docker volume ./Uploads:/app/Uploads)
                    string localPath1 = Path.Combine(Directory.GetCurrentDirectory(), "Uploads", fileNameOnly);
                    string localPath2 = Path.Combine(Directory.GetCurrentDirectory(), cvUrl.TrimStart('/'));

                    if (File.Exists(localPath1))
                    {
                        cvFileBytes = await File.ReadAllBytesAsync(localPath1);
                    }
                    else if (File.Exists(localPath2))
                    {
                        cvFileBytes = await File.ReadAllBytesAsync(localPath2);
                    }
                    else if (cvUrl.StartsWith("http", StringComparison.OrdinalIgnoreCase))
                    {
                        var httpClient = _httpClientFactory.CreateClient("FileDownload");
                        var httpResponse = await httpClient.GetAsync(cvUrl);
                        if (!httpResponse.IsSuccessStatusCode)
                        {
                            return (false, $"Không thể tải file CV (Mã lỗi: {httpResponse.StatusCode}). Vui lòng kiểm tra lại file CV.", null);
                        }
                        cvFileBytes = await httpResponse.Content.ReadAsByteArrayAsync();
                    }
                    else
                    {
                        return (false, "File CV mặc định không tồn tại trên hệ thống. Vui lòng tải lại CV mới trong hồ sơ.", null);
                    }

                    // Kiểm tra phản hồi trả về có phải trang lỗi HTML 404 hay không
                    if (cvFileBytes != null && cvFileBytes.Length > 0 && cvFileBytes.Length < 2000)
                    {
                        string headerText = System.Text.Encoding.UTF8.GetString(cvFileBytes);
                        if (headerText.TrimStart().StartsWith("<html", StringComparison.OrdinalIgnoreCase) || 
                            headerText.TrimStart().StartsWith("<!DOCTYPE", StringComparison.OrdinalIgnoreCase))
                        {
                            return (false, "File CV mặc định bị lỗi liên kết (trả về trang HTML 404). Vui lòng chọn hoặc tải lại file CV.", null);
                        }
                    }
                }
                else
                {
                    if (request.CvFile == null || request.CvFile.Length == 0)
                    {
                        return (false, "Vui lòng chọn file CV.", null);
                    }

                    using (var memoryStream = new MemoryStream())
                    {
                        await request.CvFile.CopyToAsync(memoryStream);
                        cvFileBytes = memoryStream.ToArray();
                    }

                    if (!string.IsNullOrWhiteSpace(request.CvBuilderDocumentId))
                    {
                        sourceBuilderDocument = await _context.CvBuilderDocuments
                            .AsNoTracking()
                            .FirstOrDefaultAsync(document =>
                                document.Id == request.CvBuilderDocumentId
                                && document.CandidateID == candidate.CandidateID);

                        if (sourceBuilderDocument == null)
                        {
                            return (false, "Không tìm thấy CV trực tuyến hoặc bạn không có quyền sử dụng CV này.", null);
                        }

                        var builderDisplayName = CvFileNameHelper.GetDisplayName(sourceBuilderDocument.Name, "CV");
                        originalFileName = Path.ChangeExtension(builderDisplayName, ".pdf");
                        structuredCvText = BuildCvBuilderText(sourceBuilderDocument.ContentJson);
                        if (structuredCvText.Length < 80)
                        {
                            return (false, "CV trực tuyến chưa có đủ nội dung để ứng tuyển. Vui lòng bổ sung thông tin cá nhân, kỹ năng hoặc kinh nghiệm.", null);
                        }
                    }
                    else
                    {
                        originalFileName = request.CvFile.FileName;
                    }
                    contentType = request.CvFile.ContentType;
                    cvUrl = string.Empty;
                }

                var fileValidationError = ValidateCvFile(cvFileBytes, originalFileName);
                if (fileValidationError != null)
                {
                    return (false, fileValidationError, null);
                }

                try
                {
                    if (sourceBuilderDocument == null)
                    {
                        var cvValidation = await _aiService.ValidateCvAsync(cvFileBytes, originalFileName, contentType);
                        if (!cvValidation.IsValid)
                        {
                            return (false, cvValidation.Message, null);
                        }
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Lỗi kiểm tra CV trước khi nộp: {ex.Message}");
                    return (false, "Chưa thể kiểm tra nội dung CV lúc này. Vui lòng thử lại sau.", null);
                }

                if (!useStoredCv)
                {
                    cvUrl = await _fileService.SaveFileAsync(request.CvFile!);
                }

                // 7. Lưu thông tin CV vào database trước
                var newCv = new CandidateCV
                {
                    CVID = Guid.NewGuid().ToString(),
                    CandidateID = candidate.CandidateID,
                    FilePath = cvUrl,
                    RawText = structuredCvText ?? "",
                    ExtractedEmail = null,
                    ExtractedPhone = null,
                    CVExtractedSkills = "[]",
                    Degree = null,
                    Major = null,
                    University = null,
                    YearsOfExperience = 0,
                    Certificates = "[]",
                    SourceType = sourceBuilderDocument != null
                        ? "CvBuilder"
                        : useStoredCv ? "Stored" : "Uploaded",
                    SourceDocumentId = sourceBuilderDocument?.Id,
                    CreatedAt = DateTime.Now
                };

                _context.CandidateCVs.Add(newCv);

                // 9. Ghi nhận đơn ứng tuyển trước
                var newApplication = new Application
                {
                    ApplicationID = Guid.NewGuid().ToString(),
                    JobID = request.JobId,
                    CVID = newCv.CVID,
                    Status = "Applied",
                    AppliedAt = DateTime.Now
                };

                _context.Applications.Add(newApplication);
                _context.ApplicationStatusHistories.Add(new ApplicationStatusHistory
                {
                    ApplicationID = newApplication.ApplicationID,
                    FromStatus = string.Empty,
                    ToStatus = ApplicationStatuses.Applied,
                    ChangedAtUtc = DateTime.UtcNow,
                    ChangedByAccountID = accountId,
                    Source = "ApplicationCreated"
                });

                await _context.SaveChangesAsync();

                try
                {
                    var targetGroups = new System.Collections.Generic.HashSet<string>
                    {
                        RecruitmentBackend.Hubs.AIEvaluationHub.AdminUpdatesGroup
                    };
                    if (!string.IsNullOrWhiteSpace(job.RecruiterID))
                    {
                        targetGroups.Add(RecruitmentBackend.Hubs.AIEvaluationHub.RecruiterGroup(job.RecruiterID));
                    }
                    if (!string.IsNullOrWhiteSpace(job.BranchID))
                    {
                        targetGroups.Add(RecruitmentBackend.Hubs.AIEvaluationHub.BranchGroup(job.BranchID));
                    }

                    await _hubContext.Clients.Groups(targetGroups).SendAsync("ApplicationCreated", new
                    {
                        applicationId = newApplication.ApplicationID,
                        jobId = newApplication.JobID
                    });
                }
                catch (Exception signalRException)
                {
                    Console.WriteLine("Không thể phát sự kiện hồ sơ mới: " + signalRException.Message);
                }

                // 9.5. Send notification to Recruiter
                try
                {
                    var recruiter = await _context.Recruiters.FindAsync(job.RecruiterID);
                    if (recruiter != null)
                    {
                        string positionName = "Chưa cập nhật";
                        var position = await _context.Positions.FindAsync(job.PositionID);
                        if (position != null) positionName = position.PositionName;

                        await _notificationService.CreateNotificationAsync(
                            recruiter.AccountID,
                            $"Ứng viên mới: {candidate.FullName}",
                            $"{candidate.FullName} đã ứng tuyển vị trí {positionName}, đợt {job.RecruitmentRound}. Mở chiến dịch để xem hồ sơ và kết quả phân tích.",
                            $"/recruiter/applications/{job.JobID}"
                        );
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine("Lỗi gửi thông báo ứng tuyển mới: " + ex.Message);
                }

                // 10. Đưa tác vụ đánh giá AI vào hàng đợi nền có giới hạn (BackgroundService)
                await _aiEvaluationQueue.EnqueueAsync(new AiEvaluationWorkItem(
                    newApplication.ApplicationID,
                    cvFileBytes,
                    originalFileName,
                    contentType,
                    structuredCvText));

                var dataToReturn = new
                {
                    message = "Chúc mừng! Hồ sơ của bạn đã được gửi đến nhà tuyển dụng thành công.",
                    applicationId = newApplication.ApplicationID,
                    jobId = newApplication.JobID,
                    cvId = newCv.CVID,
                    cvUrl = cvUrl,
                    aiStatus = "Processing"
                };

                return (true, "Nộp CV thành công", dataToReturn);
            }
            catch (Exception ex)
            {
                string innerError = ex.InnerException != null ? ex.InnerException.Message : ex.Message;
                return (false, $"Lỗi hệ thống khi xử lý CV: {innerError}", null);
            }
        }

    }
}
