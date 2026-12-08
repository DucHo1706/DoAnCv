using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using RecruitmentBackend.DTOs.Requests;
using RecruitmentBackend.Interfaces;
using RecruitmentBackend.Services;
using RecruitmentBackend.Data;
using RecruitmentBackend.Models;
using System;
using System.Threading.Tasks;

namespace RecruitmentBackend.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [AllowAnonymous]
    public class ChatbotController : ControllerBase
    {
        private readonly ChatbotService _chatbotService;
        private readonly AppDbContext _context;
        private readonly IFileService _fileService;

        public ChatbotController(ChatbotService chatbotService, AppDbContext context, IFileService fileService)
        {
            _chatbotService = chatbotService;
            _context = context;
            _fileService = fileService;
        }

        [HttpPost("chat")]
        [AllowAnonymous]
        [EnableRateLimiting("AiChatPolicy")]
        [RequestSizeLimit(10 * 1024 * 1024)]
        public async Task<IActionResult> Chat([FromForm] ChatRequest request)
        {
            if (request == null || (string.IsNullOrWhiteSpace(request.Prompt) && request.File == null))
            {
                return BadRequest(new { message = "Vui lòng nhập câu hỏi hoặc đính kèm CV." });
            }

            string sessionId = string.IsNullOrWhiteSpace(request.SessionId)
                ? $"guest_{Guid.NewGuid():N}"
                : request.SessionId.Trim();
            request.SessionId = sessionId;

            try
            {
                string? attachedFileUrl = null;
                // 1. Nếu có file đính kèm, kiểm tra định dạng/magic-byte trước khi upload
                if (request.File != null && request.File.Length > 0)
                {
                    var (isValidFile, validationMessage) = await RecruitmentBackend.Utilities.FileValidationHelper.ValidateCvFileAsync(request.File);
                    if (!isValidFile)
                    {
                        return BadRequest(new { message = validationMessage });
                    }
                    attachedFileUrl = await _fileService.SaveFileAsync(request.File);
                }

                // 2. Gửi sang Python để AI xử lý và bóc tách nội dung
                var aiResult = await _chatbotService.GetChatResponseAsync(request);
                if (!aiResult.IsSuccess)
                {
                    return StatusCode(503, new
                    {
                        message = string.IsNullOrWhiteSpace(aiResult.ErrorMessage)
                            ? "Trợ lý AI đang tạm thời gián đoạn. Vui lòng thử lại sau."
                            : aiResult.ErrorMessage
                    });
                }

                // 3. Lưu toàn bộ xuống DB (bao gồm cả URL file và Text bóc tách)
                var userMsg = new ChatMessage 
                { 
                    SessionId = sessionId, 
                    Role = "user", 
                    Text = string.IsNullOrWhiteSpace(request.Prompt) ? "Đã gửi tệp CV" : request.Prompt.Trim(),
                    AttachedFileUrl = attachedFileUrl,
                    ExtractedText = aiResult.ExtractedText
                };
                var aiMsg = new ChatMessage { SessionId = sessionId, Role = "ai", Text = aiResult.Reply };
                _context.ChatMessages.AddRange(userMsg, aiMsg);
                await _context.SaveChangesAsync();

                return Ok(new { reply = aiResult.Reply });
            }
            catch (Exception)
            {
                return StatusCode(503, new { message = "Trợ lý AI đang tạm thời gián đoạn. Vui lòng thử lại sau." });
            }
        }
    }
}
