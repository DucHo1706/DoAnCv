using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RecruitmentBackend.Background;
using RecruitmentBackend.Data;
using RecruitmentBackend.Services;
using System;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Security.Claims;
using System.Text.Json;
using System.Threading.Tasks;

namespace RecruitmentBackend.Controllers
{
    public class SystemSettingsModel
    {
        public int MinFitScoreThreshold { get; set; } = 70;
        public int OcrErrorNoticeThreshold { get; set; } = 15;
        public int JobDefaultDurationDays { get; set; } = 30;
        public bool AutoApproveRecruiters { get; set; } = false;
        public bool SystemMaintenanceMode { get; set; } = false;
    }

    public class SystemBroadcastRequest
    {
        public string TargetRole { get; set; } = "All"; // All, Recruiter, Candidate
        public string Title { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
    }

    [Route("api/[controller]")]
    [ApiController]
    [Authorize(Roles = "Admin")]
    public class SystemSettingsController : ControllerBase
    {
        private static readonly string SettingsFilePath = Path.Combine(Directory.GetCurrentDirectory(), "system_settings.json");
        private static SystemSettingsModel _currentSettings = LoadSettingsFromFile();

        private readonly AppDbContext _context;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly IAiEvaluationQueue _aiEvaluationQueue;
        private readonly NotificationService _notificationService;
        private readonly AuditLogService _auditLogService;

        public SystemSettingsController(
            AppDbContext context,
            IHttpClientFactory httpClientFactory,
            IAiEvaluationQueue aiEvaluationQueue,
            NotificationService notificationService,
            AuditLogService auditLogService)
        {
            _context = context;
            _httpClientFactory = httpClientFactory;
            _aiEvaluationQueue = aiEvaluationQueue;
            _notificationService = notificationService;
            _auditLogService = auditLogService;
        }

        private static SystemSettingsModel LoadSettingsFromFile()
        {
            try
            {
                if (System.IO.File.Exists(SettingsFilePath))
                {
                    string json = System.IO.File.ReadAllText(SettingsFilePath);
                    var settings = JsonSerializer.Deserialize<SystemSettingsModel>(json);
                    if (settings != null) return settings;
                }
            }
            catch
            {
                // Fallback to default
            }

            return new SystemSettingsModel();
        }

        private static void SaveSettingsToFile(SystemSettingsModel settings)
        {
            try
            {
                string json = JsonSerializer.Serialize(settings, new JsonSerializerOptions { WriteIndented = true });
                System.IO.File.WriteAllText(SettingsFilePath, json);
            }
            catch
            {
                // Ignore write errors
            }
        }

        [HttpGet]
        public IActionResult GetSettings()
        {
            return Ok(_currentSettings);
        }

        [HttpPut]
        public IActionResult UpdateSettings([FromBody] SystemSettingsModel request)
        {
            if (request == null) return BadRequest("Dữ liệu cài đặt không hợp lệ.");

            if (request.MinFitScoreThreshold < 0 || request.MinFitScoreThreshold > 100)
                return BadRequest("Ngưỡng điểm phù hợp phải từ 0 đến 100%.");

            if (request.OcrErrorNoticeThreshold < 0 || request.OcrErrorNoticeThreshold > 100)
                return BadRequest("Ngưỡng tỷ lệ lỗi OCR phải từ 0 đến 100%.");

            if (request.JobDefaultDurationDays < 1 || request.JobDefaultDurationDays > 365)
                return BadRequest("Thời hạn tin mặc định phải từ 1 đến 365 ngày.");

            _currentSettings = request;
            SaveSettingsToFile(_currentSettings);

            return Ok(new { message = "Lưu cài đặt hệ thống thành công!", settings = _currentSettings });
        }

        [HttpGet("health")]
        public async Task<IActionResult> GetSystemHealth()
        {
            bool dbConnected = false;
            try
            {
                dbConnected = await _context.Database.CanConnectAsync();
            }
            catch { }

            bool pythonAiHealthy = false;
            string pythonAiDetail = "Không thể kết nối Python AI Service";
            try
            {
                var client = _httpClientFactory.CreateClient("PythonAiProxy");
                client.Timeout = TimeSpan.FromSeconds(5);
                var resp = await client.GetAsync("health");
                pythonAiHealthy = resp.IsSuccessStatusCode;
                pythonAiDetail = pythonAiHealthy ? "Đang hoạt động bình thường" : $"HTTP {(int)resp.StatusCode}";
            }
            catch (Exception ex)
            {
                pythonAiDetail = ex.Message;
            }

            int totalApplications = await _context.Applications.CountAsync();
            int evaluatedCount = await _context.AIEvaluations.CountAsync();
            int failedOrMissingCount = await _context.Applications
                .CountAsync(a => a.AIEvaluation == null || a.AIEvaluation.FitScore <= 0);

            return Ok(new
            {
                database = new { healthy = dbConnected, detail = dbConnected ? "Kết nối SQL Server ổn định" : "Mất kết nối cơ sở dữ liệu" },
                pythonAi = new { healthy = pythonAiHealthy, detail = pythonAiDetail },
                aiQueue = new
                {
                    totalApplications,
                    evaluatedCount,
                    failedOrMissingCount
                },
                checkedAt = DateTime.Now
            });
        }

        [HttpPost("retry-failed-ai")]
        public async Task<IActionResult> RetryFailedAiEvaluations()
        {
            var pendingApps = await _context.Applications
                .AsNoTracking()
                .Include(a => a.CandidateCV)
                .Where(a => a.AIEvaluation == null || a.AIEvaluation.FitScore <= 0)
                .Select(a => new
                {
                    a.ApplicationID,
                    a.JobID,
                    FilePath = a.CandidateCV != null ? a.CandidateCV.FilePath : null
                })
                .Take(50)
                .ToListAsync();

            if (pendingApps.Count == 0)
            {
                return Ok(new { message = "Không có hồ sơ AI nào bị lỗi hoặc chờ chấm.", queuedCount = 0 });
            }

            foreach (var app in pendingApps)
            {
                string fileName = !string.IsNullOrWhiteSpace(app.FilePath)
                    ? Path.GetFileName(app.FilePath)
                    : "cv.pdf";
                await _aiEvaluationQueue.EnqueueAsync(new AiEvaluationWorkItem(
                    app.ApplicationID,
                    null,
                    fileName,
                    app.JobID,
                    app.FilePath));
            }

            var adminEmail = User.FindFirst(ClaimTypes.Email)?.Value ?? "Admin";
            await _auditLogService.WriteLogAsync(adminEmail, "Chạy lại đánh giá AI", $"Đưa {pendingApps.Count} hồ sơ vào hàng đợi AI", HttpContext.Connection.RemoteIpAddress?.ToString());

            return Ok(new { message = $"Đã đưa {pendingApps.Count} hồ sơ vào hàng đợi đánh giá AI.", queuedCount = pendingApps.Count });
        }

        [HttpPost("broadcast")]
        public async Task<IActionResult> BroadcastNotification([FromBody] SystemBroadcastRequest request)
        {
            if (request == null || string.IsNullOrWhiteSpace(request.Title) || string.IsNullOrWhiteSpace(request.Message))
            {
                return BadRequest(new { message = "Vui lòng nhập đầy đủ tiêu đề và nội dung thông báo." });
            }

            var query = _context.Accounts
                .AsNoTracking()
                .Include(a => a.RoleEntity)
                .Where(a => a.Status == "Active");

            string target = (request.TargetRole ?? "All").Trim();
            if (string.Equals(target, "Recruiter", StringComparison.OrdinalIgnoreCase))
            {
                query = query.Where(a => a.RoleEntity != null && a.RoleEntity.Name == "Recruiter");
            }
            else if (string.Equals(target, "Candidate", StringComparison.OrdinalIgnoreCase))
            {
                query = query.Where(a => a.RoleEntity != null && a.RoleEntity.Name == "Candidate");
            }

            var targetAccountIds = await query.Select(a => a.AccountID).ToListAsync();
            foreach (var accountId in targetAccountIds)
            {
                await _notificationService.CreateNotificationAsync(
                    accountId,
                    request.Title.Trim(),
                    request.Message.Trim(),
                    null
                );
            }

            var adminEmail = User.FindFirst(ClaimTypes.Email)?.Value ?? "Admin";
            await _auditLogService.WriteLogAsync(adminEmail, "Gửi thông báo toàn hệ thống", $"Nhóm: {target} ({targetAccountIds.Count} người nhận) - {request.Title.Trim()}", HttpContext.Connection.RemoteIpAddress?.ToString());

            return Ok(new
            {
                message = $"Đã gửi thông báo đến {targetAccountIds.Count} tài khoản.",
                recipientCount = targetAccountIds.Count
            });
        }

        [HttpGet("ml-status")]
        public async Task<IActionResult> GetMlModelStatus()
        {
            try
            {
                var client = _httpClientFactory.CreateClient("PythonAiProxy");
                client.Timeout = TimeSpan.FromSeconds(10);
                var resp = await client.GetAsync("api/ml/status");
                var body = await resp.Content.ReadAsStringAsync();
                if (!resp.IsSuccessStatusCode)
                {
                    return Ok(new
                    {
                        reachable = false,
                        message = $"Python AI Service trả về HTTP {(int)resp.StatusCode}."
                    });
                }
                return Content(body, "application/json");
            }
            catch (Exception ex)
            {
                return Ok(new
                {
                    reachable = false,
                    message = "Không thể kết nối Python AI Service: " + ex.Message
                });
            }
        }

        [HttpPost("train-hire-model")]
        public async Task<IActionResult> TrainHireProbabilityModel()
        {
            var labeledApps = await _context.Applications
                .AsNoTracking()
                .Include(a => a.AIEvaluation)
                .Include(a => a.CandidateCV)
                .Where(a => a.Status == "Interview" || a.Status == "Offer" || a.Status == "Hired" || a.Status == "Rejected")
                .Select(a => new
                {
                    a.Status,
                    FitScore = a.AIEvaluation != null ? (double)a.AIEvaluation.FitScore : 0.0,
                    MatchedSkills = a.AIEvaluation != null ? a.AIEvaluation.MatchedSkills : "",
                    MissingSkills = a.AIEvaluation != null ? a.AIEvaluation.MissingSkills : "",
                    Years = a.CandidateCV != null ? (a.CandidateCV.YearsOfExperience ?? 0.0) : 0.0,
                    HasDegree = a.CandidateCV != null && !string.IsNullOrWhiteSpace(a.CandidateCV.Degree)
                })
                .ToListAsync();

            static int CountJsonOrCsvItems(string? raw)
            {
                if (string.IsNullOrWhiteSpace(raw)) return 0;
                try
                {
                    var arr = JsonSerializer.Deserialize<string[]>(raw);
                    if (arr != null) return arr.Length;
                }
                catch { }
                return raw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Length;
            }

            var samples = labeledApps.Select(a => new
            {
                fit_score = a.FitScore,
                matched_skills_count = CountJsonOrCsvItems(a.MatchedSkills),
                missing_skills_count = CountJsonOrCsvItems(a.MissingSkills),
                years_of_experience = a.Years,
                semantic_similarity = a.FitScore,
                has_degree = a.HasDegree,
                label = a.Status == "Rejected" ? 0 : 1
            }).ToList();

            try
            {
                var client = _httpClientFactory.CreateClient("PythonAiProxy");
                client.Timeout = TimeSpan.FromSeconds(30);
                var payload = new StringContent(
                    JsonSerializer.Serialize(new { samples }),
                    System.Text.Encoding.UTF8,
                    "application/json");
                var resp = await client.PostAsync("api/ml/train-hire-model", payload);
                var body = await resp.Content.ReadAsStringAsync();

                var adminEmail = User.FindFirst(ClaimTypes.Email)?.Value ?? "Admin";
                await _auditLogService.WriteLogAsync(adminEmail, "Huấn luyện mô hình AI", $"Gửi {samples.Count} hồ sơ đã gán nhãn sang Python ML", HttpContext.Connection.RemoteIpAddress?.ToString());

                return Content(body, "application/json");
            }
            catch (Exception ex)
            {
                return BadRequest(new { message = "Không thể kết nối Python AI Service để huấn luyện: " + ex.Message });
            }
        }
    }
}
