using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using RecruitmentBackend.Data;
using RecruitmentBackend.DTOs.Requests;
using RecruitmentBackend.Interfaces;
using RecruitmentBackend.Services;
using RecruitmentBackend.Models;
using System;
using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Threading.Tasks;

namespace RecruitmentBackend.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class AuthController : ControllerBase
    {
        private readonly AuthService _authService;
        private readonly AppDbContext _context;
        private readonly IEmailSenderService _emailSenderService;
        private readonly AuditLogService _auditLogService;

        // Theo dõi tần suất gửi OTP khôi phục mật khẩu (Email -> (Count, LastSent))
        private static readonly ConcurrentDictionary<string, (int Count, DateTime LastSent)> _otpRequestTracker = new();
        // Giới hạn số lần nhập sai OTP để chống brute-force (tối đa 5 lần)
        private static readonly ConcurrentDictionary<string, int> _otpFailedAttempts = new();
        private const int MaxOtpVerifyAttempts = 5;
        private const int MinPasswordLength = 8;

        public AuthController(AuthService authService, AppDbContext context, IEmailSenderService emailSenderService, AuditLogService auditLogService)
        {
            _authService = authService;
            _context = context;
            _emailSenderService = emailSenderService;
            _auditLogService = auditLogService;
        }

        [HttpPost("login")]
        [EnableRateLimiting("AuthStrictPolicy")]
        public async Task<IActionResult> Login([FromBody] LoginRequest request)
        {
            try
            {
                var ipAddress = HttpContext.Connection.RemoteIpAddress?.ToString();
                var userAgent = Request.Headers.UserAgent.ToString();
                var response = await _authService.LoginAsync(request, ipAddress, userAgent);

                if (response.RequiresEmailVerification)
                {
                    await _auditLogService.WriteLogAsync(request.Email ?? "User", "Yêu cầu xác minh email", "Tài khoản chưa xác minh email lần đầu", ipAddress);
                    return Ok(response);
                }

                if (response.RequiresDeviceVerification)
                {
                    await _auditLogService.WriteLogAsync(request.Email ?? "User", "Cảnh báo thiết bị mới", $"Yêu cầu mã OTP thiết bị mới ({response.Role})", ipAddress);
                    return Ok(response);
                }

                // GHI NHẬT KÝ BẢO MẬT ĐĂNG NHẬP
                await _auditLogService.WriteLogAsync(request.Email ?? "User", "Đăng nhập hệ thống", "Xác thực tài khoản thành công", ipAddress);

                return Ok(response);
            }
            catch (Exception ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }

        public class VerifyEmailOtpRequest
        {
            public string Email { get; set; } = string.Empty;
            public string Otp { get; set; } = string.Empty;
        }

        public class ResendEmailOtpRequest
        {
            public string Email { get; set; } = string.Empty;
        }

        public class VerifyDeviceOtpRequest
        {
            public string Email { get; set; } = string.Empty;
            public string Otp { get; set; } = string.Empty;
            public bool TrustDevice { get; set; } = true;
            public string? DeviceName { get; set; }
        }

        [HttpPost("verify-email")]
        [EnableRateLimiting("AuthStrictPolicy")]
        public async Task<IActionResult> VerifyEmail([FromBody] VerifyEmailOtpRequest request)
        {
            if (request == null) return BadRequest(new { message = "Dữ liệu không hợp lệ." });
            var result = await _authService.VerifyEmailOtpAsync(request.Email, request.Otp);
            if (!result.Success)
            {
                return BadRequest(new { message = result.Message });
            }

            var ipAddress = HttpContext.Connection.RemoteIpAddress?.ToString();
            await _auditLogService.WriteLogAsync(request.Email, "Xác minh email", "Xác minh email thành công", ipAddress);
            return Ok(new { message = result.Message });
        }

        [HttpPost("resend-verification-otp")]
        [EnableRateLimiting("AuthStrictPolicy")]
        public async Task<IActionResult> ResendVerificationOtp([FromBody] ResendEmailOtpRequest request)
        {
            if (request == null || string.IsNullOrWhiteSpace(request.Email))
            {
                return BadRequest(new { message = "Vui lòng nhập email." });
            }

            try
            {
                var result = await _authService.SendEmailVerificationOtpAsync(request.Email);
                if (!result.Success)
                {
                    return BadRequest(new { message = result.Message });
                }
                return Ok(new { message = result.Message, maskedEmail = result.MaskedEmail });
            }
            catch (Exception ex)
            {
                return StatusCode(503, new { message = ex.Message });
            }
        }

        [HttpPost("verify-device-otp")]
        [EnableRateLimiting("AuthStrictPolicy")]
        public async Task<IActionResult> VerifyDeviceOtp([FromBody] VerifyDeviceOtpRequest request)
        {
            if (request == null) return BadRequest(new { message = "Dữ liệu không hợp lệ." });
            try
            {
                var ipAddress = HttpContext.Connection.RemoteIpAddress?.ToString();
                var deviceName = string.IsNullOrWhiteSpace(request.DeviceName)
                    ? Request.Headers.UserAgent.ToString()
                    : request.DeviceName;

                var response = await _authService.VerifyDeviceLoginOtpAsync(
                    request.Email,
                    request.Otp,
                    request.TrustDevice,
                    deviceName,
                    ipAddress);

                await _auditLogService.WriteLogAsync(
                    request.Email,
                    "Xác minh thiết bị mới",
                    $"Đăng nhập thành công sau xác minh OTP thiết bị mới (Tin cậy 30 ngày: {request.TrustDevice})",
                    ipAddress);

                return Ok(response);
            }
            catch (Exception ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }

        public class ForgotPasswordRequest
        {
            public string Email { get; set; }
        }

        [HttpPost("forgot-password")]
        [EnableRateLimiting("AuthStrictPolicy")]
        public async Task<IActionResult> ForgotPassword([FromBody] ForgotPasswordRequest request)
        {
            if (request == null || string.IsNullOrEmpty(request.Email))
            {
                return BadRequest(new { message = "Email không được để trống." });
            }

            var emailKey = request.Email.Trim().ToLower();
            var now = DateTime.Now;

            // KIỂM TRA TẦN SUẤT GỬI OTP (COOLDOWN 60s & GIỚI HẠN 3 LẦN / 10 PHÚT)
            if (_otpRequestTracker.TryGetValue(emailKey, out var trackingInfo))
            {
                var timeSinceLastSent = (now - trackingInfo.LastSent).TotalSeconds;
                if (timeSinceLastSent < 60)
                {
                    int remaining = (int)Math.Ceiling(60 - timeSinceLastSent);
                    return BadRequest(new { message = $"Vui lòng đợi {remaining} giây trước khi yêu cầu mã OTP mới." });
                }

                if ((now - trackingInfo.LastSent).TotalMinutes < 10)
                {
                    if (trackingInfo.Count >= 3)
                    {
                        return BadRequest(new { message = "Bạn đã vượt quá giới hạn 3 lần yêu cầu gửi OTP trong 10 phút. Vui lòng thử lại sau." });
                    }
                    _otpRequestTracker[emailKey] = (trackingInfo.Count + 1, now);
                }
                else
                {
                    _otpRequestTracker[emailKey] = (1, now);
                }
            }
            else
            {
                _otpRequestTracker[emailKey] = (1, now);
            }

            var account = await _context.Accounts.FirstOrDefaultAsync(a => a.Email == request.Email);
            if (account == null)
            {
                return Ok(new { message = "Nếu email tồn tại trong hệ thống, mã OTP khôi phục mật khẩu đã được gửi." });
            }

            var otp = RandomNumberGenerator.GetInt32(100000, 1000000).ToString();
            account.PasswordResetOtp = otp;
            account.OtpExpiry = DateTime.UtcNow.AddMinutes(10);
            _otpFailedAttempts.TryRemove(emailKey, out _);

            _context.Accounts.Update(account);
            await _context.SaveChangesAsync();

            var subject = "Mã OTP khôi phục mật khẩu - AI Recruitment";
            var body = $"Chào bạn,\n\nBạn đã yêu cầu khôi phục mật khẩu tài khoản của mình tại hệ thống AI Recruitment. Mã xác thực (OTP) của bạn là:\n\n{otp}\n\nMã này có hiệu lực trong vòng 10 phút. Nếu bạn không yêu cầu hành động này, vui lòng bảo mật tài khoản.\n\nTrân trọng,\nĐội ngũ tuyển dụng AI.";

            var emailResult = await _emailSenderService.SendEmailAsync(account.Email, subject, body, isHtml: false);

            if (!emailResult.IsSuccess)
            {
                return StatusCode(503, new { message = "Hệ thống gửi email đang tạm thời gián đoạn. Vui lòng thử lại sau." });
            }

            return Ok(new { message = "Nếu email tồn tại trong hệ thống, mã OTP khôi phục mật khẩu đã được gửi." });
        }

        public class ResetPasswordRequest
        {
            public string Email { get; set; }
            public string Otp { get; set; }
            public string NewPassword { get; set; }
        }

        [HttpPost("reset-password")]
        [EnableRateLimiting("AuthStrictPolicy")]
        public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordRequest request)
        {
            if (request == null || string.IsNullOrEmpty(request.Email) || string.IsNullOrEmpty(request.Otp) || string.IsNullOrEmpty(request.NewPassword))
            {
                return BadRequest(new { message = "Dữ liệu gửi lên không đầy đủ." });
            }

            if (request.NewPassword.Length < MinPasswordLength)
            {
                return BadRequest(new { message = $"Mật khẩu mới phải có ít nhất {MinPasswordLength} ký tự." });
            }

            var emailKey = request.Email.Trim().ToLower();
            var account = await _context.Accounts.FirstOrDefaultAsync(a => a.Email == request.Email);
            if (account == null || string.IsNullOrEmpty(account.PasswordResetOtp))
            {
                return BadRequest(new { message = "Mã xác thực OTP không chính xác hoặc đã hết hạn." });
            }

            if (account.OtpExpiry == null || account.OtpExpiry < DateTime.UtcNow)
            {
                account.PasswordResetOtp = null;
                account.OtpExpiry = null;
                _otpFailedAttempts.TryRemove(emailKey, out _);
                await _context.SaveChangesAsync();
                return BadRequest(new { message = "Mã xác thực OTP đã hết hạn." });
            }

            if (!CryptographicOperations.FixedTimeEquals(
                System.Text.Encoding.UTF8.GetBytes(account.PasswordResetOtp),
                System.Text.Encoding.UTF8.GetBytes(request.Otp.Trim())))
            {
                int attempts = _otpFailedAttempts.AddOrUpdate(emailKey, 1, (_, current) => current + 1);
                if (attempts >= MaxOtpVerifyAttempts)
                {
                    account.PasswordResetOtp = null;
                    account.OtpExpiry = null;
                    _otpFailedAttempts.TryRemove(emailKey, out _);
                    await _context.SaveChangesAsync();
                    return BadRequest(new { message = "Bạn đã nhập sai OTP quá nhiều lần. Vui lòng yêu cầu mã OTP mới." });
                }
                return BadRequest(new { message = "Mã xác thực OTP không chính xác." });
            }

            var passwordHasher = new Microsoft.AspNetCore.Identity.PasswordHasher<Account>();
            account.PasswordHash = passwordHasher.HashPassword(account, request.NewPassword);
            account.PasswordResetOtp = null;
            account.OtpExpiry = null;
            account.AccessFailedCount = 0;
            account.LockoutEnd = null;

            _context.Accounts.Update(account);
            await _context.SaveChangesAsync();

            // XÓA THEO DÕI OTP KHI ĐỔI MẬT KHẨU THÀNH CÔNG
            _otpRequestTracker.TryRemove(emailKey, out _);
            _otpFailedAttempts.TryRemove(emailKey, out _);

            return Ok(new { message = "Khôi phục mật khẩu thành công! Bạn có thể sử dụng mật khẩu mới để đăng nhập." });
        }

        public class ChangePasswordRequest
        {
            public string CurrentPassword { get; set; }
            public string NewPassword { get; set; }
        }

        [HttpPost("change-password")]
        [Microsoft.AspNetCore.Authorization.Authorize]
        public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequest request)
        {
            if (request == null || string.IsNullOrEmpty(request.CurrentPassword) || string.IsNullOrEmpty(request.NewPassword))
            {
                return BadRequest(new { message = "Dữ liệu không hợp lệ." });
            }

            if (request.NewPassword.Length < MinPasswordLength)
            {
                return BadRequest(new { message = $"Mật khẩu mới phải có ít nhất {MinPasswordLength} ký tự." });
            }

            string accountId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(accountId)) return Unauthorized("Không xác định được tài khoản.");

            var account = await _context.Accounts.FindAsync(accountId);
            if (account == null) return NotFound("Tài khoản không tồn tại.");

            var passwordHasher = new Microsoft.AspNetCore.Identity.PasswordHasher<Account>();
            var verificationResult = passwordHasher.VerifyHashedPassword(
                account,
                account.PasswordHash ?? string.Empty,
                request.CurrentPassword
            );

            if (verificationResult == Microsoft.AspNetCore.Identity.PasswordVerificationResult.Failed)
            {
                return BadRequest("Mật khẩu hiện tại không chính xác.");
            }

            account.PasswordHash = passwordHasher.HashPassword(account, request.NewPassword);
            _context.Accounts.Update(account);
            await _context.SaveChangesAsync();

            return Ok(new { message = "Đổi mật khẩu thành công!" });
        }
    }
}