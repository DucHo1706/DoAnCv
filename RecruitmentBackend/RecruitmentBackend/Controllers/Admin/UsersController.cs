using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using RecruitmentBackend.DTOs.Requests;
using RecruitmentBackend.Interfaces;
using RecruitmentBackend.Services;
using RecruitmentBackend.Data;
using System.Security.Claims;
using System.Threading.Tasks;

namespace RecruitmentBackend.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize(Roles = "Admin")] // Khóa API: Yêu cầu phải đăng nhập và là Admin!
    public class UsersController : ControllerBase
    {
        private readonly UserService _userService;
        private readonly AuditLogService _auditLogService;
        private readonly AppDbContext _context;
        private readonly AuthService _authService;

        public UsersController(
            UserService userService,
            AuditLogService auditLogService,
            AppDbContext context,
            AuthService authService)
        {
            _userService = userService;
            _auditLogService = auditLogService;
            _context = context;
            _authService = authService;
        }

        // 1. API Lấy danh sách toàn bộ người dùng cho Admin
        [HttpGet]
        public async Task<IActionResult> GetUsers()
        {
            var users = await _userService.GetAllUsersAsync();
            return Ok(users);
        }

        // 2. API Khóa / Mở khóa tài khoản (Ban/Unban)
        [HttpPut("{id}/toggle-status")]
        public async Task<IActionResult> ToggleUserStatus(string id)
        {
            var callerId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (!string.IsNullOrEmpty(callerId) && callerId == id)
            {
                return BadRequest(new { message = "Không thể tự khóa tài khoản đang đăng nhập." });
            }

            var targetAccount = await _context.Accounts.FindAsync(id);
            var targetEmail = targetAccount?.Email ?? id;

            var result = await _userService.ToggleUserStatusAsync(id);
            if (!result.Success) return NotFound(new { message = result.Message });
            
            // GHI NHẬT KÝ HỆ THỐNG
            var adminEmail = User.FindFirst(ClaimTypes.Email)?.Value ?? "Admin";
            var ipAddress = HttpContext.Connection.RemoteIpAddress?.ToString();
            var actionText = result.NewStatus == "Active" ? "Mở khóa tài khoản" : "Khóa tài khoản";
            await _auditLogService.WriteLogAsync(adminEmail, actionText, $"Tài khoản: {targetEmail}", ipAddress);

            return Ok(new { message = result.Message, newStatus = result.NewStatus });
        }

        // 3. API Tạo tài khoản mới
        [HttpPost]
        public async Task<IActionResult> CreateUser([FromBody] CreateUserRequest request)
        {
            var result = await _userService.CreateUserAsync(request);
            if (!result.Success) return BadRequest(new { message = result.Message });

            // GHI NHẬT KÝ HỆ THỐNG
            var adminEmail = User.FindFirst(ClaimTypes.Email)?.Value ?? "Admin";
            var ipAddress = HttpContext.Connection.RemoteIpAddress?.ToString();
            await _auditLogService.WriteLogAsync(adminEmail, "Tạo tài khoản", $"Tài khoản: {request.Email} ({request.Role})", ipAddress);

            return Ok(new { message = result.Message });
        }

        // 4. API Cập nhật tài khoản
        [HttpPut("{id}")]
        public async Task<IActionResult> UpdateUser(string id, [FromBody] UpdateUserRequest request)
        {
            var targetAccount = await _context.Accounts.FindAsync(id);
            var targetEmail = targetAccount?.Email ?? id;

            var result = await _userService.UpdateUserAsync(id, request);
            if (!result.Success) return BadRequest(new { message = result.Message });

            // GHI NHẬT KÝ HỆ THỐNG
            var adminEmail = User.FindFirst(ClaimTypes.Email)?.Value ?? "Admin";
            var ipAddress = HttpContext.Connection.RemoteIpAddress?.ToString();
            await _auditLogService.WriteLogAsync(adminEmail, "Cập nhật tài khoản", $"Tài khoản: {targetEmail}", ipAddress);

            return Ok(new { message = result.Message });
        }

        // 5. API Admin đặt lại mật khẩu cho người dùng
        [HttpPost("{id}/reset-password")]
        public async Task<IActionResult> ResetUserPassword(string id, [FromBody] AdminResetPasswordRequest request)
        {
            if (request == null || string.IsNullOrWhiteSpace(request.NewPassword) || request.NewPassword.Trim().Length < 6)
            {
                return BadRequest(new { message = "Mật khẩu mới phải có ít nhất 6 ký tự." });
            }

            var account = await _context.Accounts.FindAsync(id);
            if (account == null) return NotFound(new { message = "Không tìm thấy tài khoản." });

            var hasher = new Microsoft.AspNetCore.Identity.PasswordHasher<RecruitmentBackend.Models.Account>();
            account.PasswordHash = hasher.HashPassword(account, request.NewPassword.Trim());
            account.AccessFailedCount = 0;
            account.LockoutEnd = null;
            account.UpdatedAt = DateTime.Now;
            await _context.SaveChangesAsync();

            var adminEmail = User.FindFirst(ClaimTypes.Email)?.Value ?? "Admin";
            var ipAddress = HttpContext.Connection.RemoteIpAddress?.ToString();
            await _auditLogService.WriteLogAsync(adminEmail, "Đặt lại mật khẩu", $"Tài khoản: {account.Email}", ipAddress);

            return Ok(new { message = $"Đã đặt lại mật khẩu cho tài khoản {account.Email}." });
        }

        // 6. API Đăng ký tài khoản dành riêng cho Ứng viên (Không cần đăng nhập Admin)
        [AllowAnonymous]
        [EnableRateLimiting("AuthStrictPolicy")]
        [HttpPost("register")]
        public async Task<IActionResult> RegisterCandidate([FromBody] CreateUserRequest request)
        {
            request.Role = "Candidate"; // Bắt buộc là Candidate để tránh bị hack quyền Admin
            var result = await _userService.CreateUserAsync(request, requireEmailVerification: true);
            if (!result.Success) return BadRequest(new { message = result.Message });

            try
            {
                var otpResult = await _authService.SendEmailVerificationOtpAsync(request.Email);
                return Ok(new
                {
                    message = "Đăng ký thành công! Vui lòng nhập mã xác minh 6 số đã được gửi tới email của bạn.",
                    requiresEmailVerification = true,
                    email = request.Email.Trim(),
                    maskedEmail = otpResult.MaskedEmail
                });
            }
            catch (Exception)
            {
                return Ok(new
                {
                    message = "Đăng ký thành công! Tạm thời chưa gửi được email OTP, bạn có thể bấm gửi lại mã xác minh khi đăng nhập.",
                    requiresEmailVerification = true,
                    email = request.Email.Trim()
                });
            }
        }
    }

    public class AdminResetPasswordRequest
    {
        public string NewPassword { get; set; } = string.Empty;
    }
}
