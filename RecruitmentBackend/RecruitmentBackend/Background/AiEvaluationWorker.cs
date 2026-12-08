using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RecruitmentBackend.Constants;
using RecruitmentBackend.Data;
using RecruitmentBackend.Interfaces;
using RecruitmentBackend.Services;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace RecruitmentBackend.Background
{
    public sealed class AiEvaluationWorker : BackgroundService
    {
        private const int MaxConcurrency = 3;

        private readonly IAiEvaluationQueue _queue;
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly IHostEnvironment _environment;
        private readonly ILogger<AiEvaluationWorker> _logger;
        private readonly SemaphoreSlim _concurrencyLimiter = new(MaxConcurrency, MaxConcurrency);

        public AiEvaluationWorker(
            IAiEvaluationQueue queue,
            IServiceScopeFactory scopeFactory,
            IHttpClientFactory httpClientFactory,
            IHostEnvironment environment,
            ILogger<AiEvaluationWorker> logger)
        {
            _queue = queue;
            _scopeFactory = scopeFactory;
            _httpClientFactory = httpClientFactory;
            _environment = environment;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            var runningTasks = new List<Task>();

            try
            {
                await Task.Delay(TimeSpan.FromSeconds(3), stoppingToken);
                await RecoverOrphanedApplicationsAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Không thể kiểm tra phục hồi hồ sơ AI khi khởi động.");
            }

            try
            {
                await foreach (var item in _queue.ReadAllAsync(stoppingToken))
                {
                    await _concurrencyLimiter.WaitAsync(stoppingToken);

                    var task = Task.Run(async () =>
                    {
                        try
                        {
                            await ProcessWorkItemAsync(item, stoppingToken);
                        }
                        finally
                        {
                            _concurrencyLimiter.Release();
                        }
                    }, stoppingToken);

                    runningTasks.Add(task);
                    runningTasks.RemoveAll(t => t.IsCompleted);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                // Graceful shutdown
            }

            if (runningTasks.Count > 0)
            {
                try
                {
                    await Task.WhenAll(runningTasks);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Một số tác vụ AI kết thúc sớm khi ứng dụng dừng.");
                }
            }
        }

        private async Task ProcessWorkItemAsync(AiEvaluationWorkItem item, CancellationToken stoppingToken)
        {
            try
            {
                byte[]? bytes = item.CvFileBytes;
                string fileName = item.FileName;
                string contentType = item.ContentType;
                string? structuredText = item.StructuredCvText;

                if (bytes == null && string.IsNullOrWhiteSpace(structuredText))
                {
                    var loaded = await LoadCvPayloadForRecoveryAsync(item.ApplicationId, stoppingToken);
                    if (loaded == null)
                    {
                        _logger.LogWarning("Bỏ qua phục hồi hồ sơ {ApplicationId} do không tìm thấy tệp CV.", item.ApplicationId);
                        return;
                    }
                    (bytes, fileName, contentType, structuredText) = loaded.Value;
                }

                await using var scope = _scopeFactory.CreateAsyncScope();
                var aiEvaluationService = scope.ServiceProvider.GetRequiredService<AiEvaluationService>();
                await aiEvaluationService.RunAiEvaluationInBackgroundAsync(
                    item.ApplicationId,
                    bytes ?? new byte[] { 0 },
                    fileName,
                    contentType,
                    structuredText);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi xử lý nền đánh giá AI cho hồ sơ {ApplicationId}.", item.ApplicationId);
            }
        }

        private async Task RecoverOrphanedApplicationsAsync(CancellationToken stoppingToken)
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var cutoff = DateTime.UtcNow.AddHours(-24);

            var orphanedIds = await context.Applications
                .AsNoTracking()
                .Where(a => a.AppliedAt >= cutoff
                            && a.Status != ApplicationStatuses.Withdrawn
                            && a.Status != ApplicationStatuses.Rejected
                            && !context.AIEvaluations.Any(e => e.ApplicationID == a.ApplicationID))
                .OrderBy(a => a.AppliedAt)
                .Select(a => a.ApplicationID)
                .Take(30)
                .ToListAsync(stoppingToken);

            if (orphanedIds.Count == 0)
            {
                return;
            }

            _logger.LogInformation("Phát hiện {Count} hồ sơ chưa có kết quả AI sau khởi động; đang đưa lại vào hàng đợi.", orphanedIds.Count);
            foreach (var appId in orphanedIds)
            {
                await _queue.EnqueueAsync(
                    new AiEvaluationWorkItem(appId, null, "recovered-cv.pdf", "application/pdf", null),
                    stoppingToken);
            }
        }

        private async Task<(byte[] Bytes, string FileName, string ContentType, string? StructuredText)?> LoadCvPayloadForRecoveryAsync(
            string applicationId,
            CancellationToken stoppingToken)
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var cv = await (
                from application in context.Applications.AsNoTracking()
                join candidateCv in context.CandidateCVs.AsNoTracking() on application.CVID equals candidateCv.CVID
                where application.ApplicationID == applicationId
                select new { candidateCv.FilePath, candidateCv.RawText }
            ).FirstOrDefaultAsync(stoppingToken);

            if (cv == null) return null;

            if (!string.IsNullOrWhiteSpace(cv.FilePath))
            {
                var fileName = Path.GetFileName(
                    Uri.TryCreate(cv.FilePath, UriKind.Absolute, out var parsedUri) ? parsedUri.AbsolutePath : cv.FilePath);
                var localCandidates = new[]
                {
                    Path.Combine(_environment.ContentRootPath, "Uploads", fileName),
                    Path.Combine(_environment.ContentRootPath, cv.FilePath.TrimStart('/', '\\'))
                };

                byte[]? bytes = null;
                var localPath = localCandidates.FirstOrDefault(File.Exists);
                if (localPath != null)
                {
                    bytes = await File.ReadAllBytesAsync(localPath, stoppingToken);
                }
                else if (Uri.TryCreate(cv.FilePath, UriKind.Absolute, out var remoteUri)
                         && (remoteUri.Scheme == Uri.UriSchemeHttp || remoteUri.Scheme == Uri.UriSchemeHttps))
                {
                    var client = _httpClientFactory.CreateClient("FileDownload");
                    bytes = await client.GetByteArrayAsync(remoteUri, stoppingToken);
                }

                if (bytes != null && bytes.Length > 0)
                {
                    var ext = Path.GetExtension(fileName).ToLowerInvariant();
                    var contentType = ext switch
                    {
                        ".pdf" => "application/pdf",
                        ".docx" => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
                        ".png" => "image/png",
                        ".jpg" or ".jpeg" => "image/jpeg",
                        ".webp" => "image/webp",
                        _ => "application/octet-stream"
                    };
                    return (bytes, fileName, contentType, null);
                }
            }

            if (!string.IsNullOrWhiteSpace(cv.RawText))
            {
                return (new byte[] { 0 }, "CV-truc-tuyen.pdf", "application/pdf", cv.RawText);
            }

            return null;
        }
    }
}
