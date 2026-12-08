using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using RecruitmentBackend.Utilities;
using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace RecruitmentBackend.Controllers
{
    [Route("api/cv-preview")]
    [ApiController]
    [Authorize]
    public class CvPreviewController : ControllerBase
    {
        private readonly IHttpClientFactory _httpClientFactory;

        public CvPreviewController(IHttpClientFactory httpClientFactory)
        {
            _httpClientFactory = httpClientFactory;
        }

        public class CvPreviewAnalyzeFormRequest
        {
            [FromForm(Name = "file")]
            public IFormFile? File { get; set; }

            [FromForm(Name = "job_description")]
            public string? JobDescription { get; set; }

            [FromForm(Name = "job_title")]
            public string? JobTitle { get; set; }

            [FromForm(Name = "company_name")]
            public string? CompanyName { get; set; }

            [FromForm(Name = "cv_text")]
            public string? CvText { get; set; }
        }

        [HttpPost("analyze")]
        [EnableRateLimiting("AiCvAnalysisPolicy")]
        [Consumes("multipart/form-data")]
        [RequestSizeLimit(10 * 1024 * 1024)]
        public async Task<IActionResult> AnalyzePreview(
            [FromForm] CvPreviewAnalyzeFormRequest request,
            CancellationToken cancellationToken)
        {
            var file = request.File;
            var jobDescription = request.JobDescription;
            var jobTitle = request.JobTitle;
            var companyName = request.CompanyName;
            var cvText = request.CvText;

            if ((file == null || file.Length == 0) && string.IsNullOrWhiteSpace(cvText))
            {
                return BadRequest(new { status = "error", message = "Vui lòng chọn tệp CV hợp lệ (PDF, DOCX hoặc ảnh)." });
            }

            if (string.IsNullOrWhiteSpace(jobDescription))
            {
                return BadRequest(new { status = "error", message = "Thiếu mô tả công việc (JD) để đối chiếu CV." });
            }

            // Chỉ kiểm tra magic-byte của file khi không có cv_text đi kèm (luồng CV Builder có thể gửi kèm placeholder file + cv_text)
            if (file != null && file.Length > 0 && string.IsNullOrWhiteSpace(cvText))
            {
                var (isValidFile, validationMessage) = await FileValidationHelper.ValidateCvFileAsync(file);
                if (!isValidFile)
                {
                    return BadRequest(new { status = "error", message = validationMessage });
                }
            }

            var client = _httpClientFactory.CreateClient("PythonAiProxy");
            using var content = new MultipartFormDataContent();
            Stream? fileStream = null;
            try
            {
                if (file != null && file.Length > 0)
                {
                    fileStream = file.OpenReadStream();
                    var fileContent = new StreamContent(fileStream);
                    if (!string.IsNullOrWhiteSpace(file.ContentType))
                    {
                        fileContent.Headers.ContentType = new MediaTypeHeaderValue(file.ContentType);
                    }
                    content.Add(fileContent, "file", file.FileName);
                }
                else
                {
                    var textBytes = Encoding.UTF8.GetBytes(cvText ?? string.Empty);
                    var fallbackContent = new ByteArrayContent(textBytes);
                    fallbackContent.Headers.ContentType = new MediaTypeHeaderValue("text/plain");
                    content.Add(fallbackContent, "file", "cv-online.txt");
                }

                content.Add(new StringContent(jobDescription.Trim()), "job_description");
                content.Add(new StringContent(jobTitle ?? string.Empty), "job_title");
                content.Add(new StringContent(companyName ?? "AI Recruitment"), "company_name");
                if (!string.IsNullOrWhiteSpace(cvText))
                {
                    content.Add(new StringContent(cvText), "cv_text");
                }

                using var response = await client.PostAsync("analyze-cv-preview", content, cancellationToken);
                var body = await response.Content.ReadAsStringAsync(cancellationToken);
                return BuildProxyResult(response.StatusCode, body);
            }
            catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                return StatusCode(504, new
                {
                    status = "error",
                    message = "Quá thời gian chờ phản hồi từ dịch vụ phân tích AI. Vui lòng thử lại sau."
                });
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                return StatusCode(499, new
                {
                    status = "error",
                    message = "Yêu cầu phân tích CV đã bị hủy."
                });
            }
            catch (Exception)
            {
                return StatusCode(503, new
                {
                    status = "error",
                    message = "Dịch vụ phân tích AI đang tạm thời gián đoạn. Vui lòng thử lại sau."
                });
            }
            finally
            {
                fileStream?.Dispose();
            }
        }

        [HttpPost("star")]
        public Task<IActionResult> AnalyzeStar([FromBody] JsonElement payload, CancellationToken cancellationToken) =>
            ForwardJsonAsync("analyze-cv-star", payload, cancellationToken);

        [HttpPost("language")]
        public Task<IActionResult> AnalyzeLanguage([FromBody] JsonElement payload, CancellationToken cancellationToken) =>
            ForwardJsonAsync("analyze-cv-language", payload, cancellationToken);

        [HttpPost("interview")]
        public Task<IActionResult> AnalyzeInterview([FromBody] JsonElement payload, CancellationToken cancellationToken) =>
            ForwardJsonAsync("analyze-cv-interview", payload, cancellationToken);

        private async Task<IActionResult> ForwardJsonAsync(string endpoint, JsonElement payload, CancellationToken cancellationToken)
        {
            if (payload.ValueKind != JsonValueKind.Object)
            {
                return BadRequest(new { status = "error", message = "Dữ liệu yêu cầu phân tích không hợp lệ." });
            }

            var client = _httpClientFactory.CreateClient("PythonAiProxy");
            using var content = new StringContent(payload.GetRawText(), Encoding.UTF8, "application/json");
            try
            {
                using var response = await client.PostAsync(endpoint, content, cancellationToken);
                var body = await response.Content.ReadAsStringAsync(cancellationToken);
                return BuildProxyResult(response.StatusCode, body);
            }
            catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                return StatusCode(504, new
                {
                    status = "error",
                    message = "Quá thời gian chờ phản hồi từ dịch vụ phân tích AI. Vui lòng thử lại sau."
                });
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                return StatusCode(499, new
                {
                    status = "error",
                    message = "Yêu cầu phân tích đã bị hủy."
                });
            }
            catch (Exception)
            {
                return StatusCode(503, new
                {
                    status = "error",
                    message = "Dịch vụ phân tích AI đang tạm thời gián đoạn. Vui lòng thử lại sau."
                });
            }
        }

        private IActionResult BuildProxyResult(HttpStatusCode statusCode, string body)
        {
            int numericCode = (int)statusCode;
            if (numericCode >= 200 && numericCode < 300)
            {
                return new ContentResult
                {
                    StatusCode = numericCode,
                    Content = string.IsNullOrWhiteSpace(body) ? "{\"status\":\"success\"}" : body,
                    ContentType = "application/json"
                };
            }

            string? extractedMessage = TryExtractErrorMessage(body);

            if (statusCode == HttpStatusCode.TooManyRequests)
            {
                return StatusCode(429, new
                {
                    status = "error",
                    message = string.IsNullOrWhiteSpace(extractedMessage)
                        ? "Hệ thống AI đang bận xử lý nhiều yêu cầu. Vui lòng đợi vài giây rồi thử lại."
                        : extractedMessage
                });
            }

            if (numericCode >= 400 && numericCode < 500)
            {
                return StatusCode(400, new
                {
                    status = "error",
                    message = string.IsNullOrWhiteSpace(extractedMessage)
                        ? "Dữ liệu CV hoặc mô tả công việc không hợp lệ. Vui lòng kiểm tra lại."
                        : extractedMessage
                });
            }

            return StatusCode(503, new
            {
                status = "error",
                message = string.IsNullOrWhiteSpace(extractedMessage)
                    ? "Dịch vụ phân tích AI đang tạm thời gián đoạn. Vui lòng thử lại sau."
                    : extractedMessage
            });
        }

        private static string? TryExtractErrorMessage(string? body)
        {
            if (string.IsNullOrWhiteSpace(body)) return null;
            try
            {
                using var doc = JsonDocument.Parse(body);
                var root = doc.RootElement;
                if (root.ValueKind != JsonValueKind.Object) return null;

                if (root.TryGetProperty("message", out var msgProp) && msgProp.ValueKind == JsonValueKind.String)
                {
                    return msgProp.GetString();
                }
                if (root.TryGetProperty("detail", out var detailProp))
                {
                    if (detailProp.ValueKind == JsonValueKind.String)
                    {
                        return detailProp.GetString();
                    }
                    if (detailProp.ValueKind == JsonValueKind.Object &&
                        detailProp.TryGetProperty("message", out var nestedMsg) &&
                        nestedMsg.ValueKind == JsonValueKind.String)
                    {
                        return nestedMsg.GetString();
                    }
                }
            }
            catch
            {
                // Ignore non-JSON body from upstream proxy
            }
            return null;
        }
    }
}
