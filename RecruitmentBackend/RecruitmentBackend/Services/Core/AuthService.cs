using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using RecruitmentBackend.Data;
using RecruitmentBackend.DTOs.Requests;
using RecruitmentBackend.DTOs.Responses;
using RecruitmentBackend.Interfaces;
using RecruitmentBackend.Models;
using System;
using System.Collections.Generic;
using System.IdentityModel.Tokens.Jwt;
using System.Linq;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;

namespace RecruitmentBackend.Services
{
    public class AuthService
    {
        private readonly AppDbContext _context;
        private readonly IConfiguration _config;
        private readonly IEmailSenderService _emailSenderService;
        private const int MaxDeviceOtpAttempts = 5;

        public AuthService(
            AppDbContext context,
            IConfiguration config,
            IEmailSenderService emailSenderService)
        {
            _context = context;
            _config = config;
            _emailSenderService = emailSenderService;
        }

        public async Task<LoginResponse> LoginAsync(
            LoginRequest request,
            string? ipAddress = null,
            string? userAgent = null)
        {
            string normalizedEmail = (request.Email ?? string.Empty).Trim();
            var account = await _context.Accounts
                .Include(a => a.RoleEntity)
                .FirstOrDefaultAsync(a => a.Email == normalizedEmail);

            if (account == null)
            {
                throw new Exception("Email hoặc mật khẩu không chính xác.");
            }

            // Kiểm tra tài khoản có đang bị khóa tạm thời do nhập sai quá 5 lần không
            if (account.LockoutEnd != null && account.LockoutEnd > DateTime.Now)
            {
                var remainingMinutes = Math.Ceiling((account.LockoutEnd.Value - DateTime.Now).TotalMinutes);
                throw new Exception($"Tài khoản của bạn tạm thời bị khóa do nhập sai mật khẩu quá 5 lần. Vui lòng thử lại sau {remainingMinutes} phút.");
            }

            if (account.Status != "Active")
            {
                throw new Exception("Tài khoản của bạn đã bị khóa.");
            }

            var passwordHasher = new Microsoft.AspNetCore.Identity.PasswordHasher<Account>();
            var verificationResult = passwordHasher.VerifyHashedPassword(
                account,
                account.PasswordHash ?? string.Empty,
                request.Password
            );

            if (verificationResult == Microsoft.AspNetCore.Identity.PasswordVerificationResult.Failed)
            {
                account.AccessFailedCount += 1;
                if (account.AccessFailedCount >= 5)
                {
                    account.LockoutEnd = DateTime.Now.AddMinutes(15);
                    _context.Accounts.Update(account);
                    await _context.SaveChangesAsync();
                    throw new Exception("Bạn đã nhập sai mật khẩu quá 5 lần. Tài khoản tạm thời bị khóa trong 15 phút.");
                }
                _context.Accounts.Update(account);
                await _context.SaveChangesAsync();

                var remainingAttempts = 5 - account.AccessFailedCount;
                throw new Exception($"Mật khẩu không chính xác. Bạn còn {remainingAttempts} lần thử lại trước khi bị khóa tài khoản.");
            }

            // Mật khẩu đúng -> reset số lần nhập sai
            account.AccessFailedCount = 0;
            account.LockoutEnd = null;

            string effectiveRole = await ResolveEffectiveRoleAsync(account);
            bool emailServiceConfigured = IsEmailServiceConfigured();

            // BƯỚC 1: Yêu cầu xác minh email lần đầu nếu tài khoản chưa xác minh (khi SMTP đã cấu hình)
            if (!account.IsEmailVerified && emailServiceConfigured)
            {
                await IssueAndSendEmailVerificationOtpAsync(account);
                return new LoginResponse
                {
                    RequiresEmailVerification = true,
                    Email = account.Email,
                    MaskedEmail = MaskEmail(account.Email),
                    Role = effectiveRole,
                    Message = "Tài khoản chưa xác minh email. Chúng tôi đã gửi mã xác minh 6 số tới hộp thư của bạn."
                };
            }

            // BƯỚC 2: Bảo vệ Admin & Recruiter bằng xác minh thiết bị mới (2FA Email OTP khi SMTP đã cấu hình)
            bool requiresNewDeviceGuard =
                emailServiceConfigured
                && (string.Equals(effectiveRole, "Admin", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(effectiveRole, "Recruiter", StringComparison.OrdinalIgnoreCase));

            if (requiresNewDeviceGuard)
            {
                var trustedDevice = await FindValidTrustedDeviceAsync(account.AccountID, request.TrustedDeviceToken);
                if (trustedDevice == null)
                {
                    await IssueAndSendNewDeviceOtpAsync(account, effectiveRole, ipAddress, request.DeviceName ?? userAgent);
                    return new LoginResponse
                    {
                        RequiresDeviceVerification = true,
                        Email = account.Email,
                        MaskedEmail = MaskEmail(account.Email),
                        Role = effectiveRole,
                        Message = $"Phát hiện đăng nhập tài khoản {effectiveRole} từ thiết bị mới. Vui lòng nhập mã xác minh 6 số đã gửi về email {MaskEmail(account.Email)}."
                    };
                }

                trustedDevice.LastUsedAt = DateTime.UtcNow;
                trustedDevice.IpAddress = TrimLength(ipAddress, 64);
                _context.TrustedDevices.Update(trustedDevice);
            }

            _context.Accounts.Update(account);
            await _context.SaveChangesAsync();

            return await BuildAuthenticatedResponseAsync(account, effectiveRole, request.TrustedDeviceToken);
        }

        public async Task<(bool Success, string Message, string? MaskedEmail)> SendEmailVerificationOtpAsync(string email)
        {
            string normalizedEmail = (email ?? string.Empty).Trim();
            var account = await _context.Accounts.FirstOrDefaultAsync(a => a.Email == normalizedEmail);
            if (account == null)
            {
                return (false, "Không tìm thấy tài khoản với email này.", null);
            }

            if (account.IsEmailVerified)
            {
                return (true, "Email tài khoản này đã được xác minh trước đó. Bạn có thể đăng nhập ngay.", MaskEmail(account.Email));
            }

            await IssueAndSendEmailVerificationOtpAsync(account);
            return (true, $"Mã xác minh 6 số đã được gửi tới {MaskEmail(account.Email)}.", MaskEmail(account.Email));
        }

        public async Task<(bool Success, string Message)> VerifyEmailOtpAsync(string email, string otp)
        {
            string normalizedEmail = (email ?? string.Empty).Trim();
            string cleanOtp = (otp ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(normalizedEmail) || string.IsNullOrWhiteSpace(cleanOtp))
            {
                return (false, "Vui lòng nhập đầy đủ email và mã xác minh 6 số.");
            }

            var account = await _context.Accounts.FirstOrDefaultAsync(a => a.Email == normalizedEmail);
            if (account == null)
            {
                return (false, "Mã xác minh không chính xác hoặc đã hết hạn.");
            }

            if (account.IsEmailVerified)
            {
                return (true, "Email đã được xác minh thành công! Bạn có thể đăng nhập ngay.");
            }

            if (string.IsNullOrWhiteSpace(account.EmailVerificationOtp)
                || account.EmailVerificationOtpExpiry == null
                || account.EmailVerificationOtpExpiry < DateTime.UtcNow)
            {
                return (false, "Mã xác minh đã hết hạn. Vui lòng bấm gửi lại mã mới.");
            }

            if (!FixedTimeEqualsString(account.EmailVerificationOtp, cleanOtp))
            {
                return (false, "Mã xác minh 6 số không chính xác.");
            }

            account.IsEmailVerified = true;
            account.EmailVerificationOtp = null;
            account.EmailVerificationOtpExpiry = null;
            account.UpdatedAt = DateTime.Now;
            _context.Accounts.Update(account);
            await _context.SaveChangesAsync();

            return (true, "Xác minh email thành công! Bạn có thể đăng nhập vào hệ thống ngay bây giờ.");
        }

        public async Task<LoginResponse> VerifyDeviceLoginOtpAsync(
            string email,
            string otp,
            bool trustDevice,
            string? deviceName,
            string? ipAddress)
        {
            string normalizedEmail = (email ?? string.Empty).Trim();
            string cleanOtp = (otp ?? string.Empty).Trim();

            if (string.IsNullOrWhiteSpace(normalizedEmail) || string.IsNullOrWhiteSpace(cleanOtp))
            {
                throw new Exception("Vui lòng nhập đầy đủ email và mã xác minh 6 số.");
            }

            var account = await _context.Accounts
                .Include(a => a.RoleEntity)
                .FirstOrDefaultAsync(a => a.Email == normalizedEmail);

            if (account == null || account.Status != "Active")
            {
                throw new Exception("Phiên xác minh không hợp lệ hoặc tài khoản đã bị khóa.");
            }

            if (string.IsNullOrWhiteSpace(account.LoginOtp)
                || account.LoginOtpExpiry == null
                || account.LoginOtpExpiry < DateTime.UtcNow)
            {
                account.LoginOtp = null;
                account.LoginOtpExpiry = null;
                account.LoginOtpFailedAttempts = 0;
                await _context.SaveChangesAsync();
                throw new Exception("Mã xác minh thiết bị đã hết hạn (5 phút). Vui lòng đăng nhập lại để nhận mã mới.");
            }

            if (!FixedTimeEqualsString(account.LoginOtp, cleanOtp))
            {
                account.LoginOtpFailedAttempts += 1;
                if (account.LoginOtpFailedAttempts >= MaxDeviceOtpAttempts)
                {
                    account.LoginOtp = null;
                    account.LoginOtpExpiry = null;
                    account.LoginOtpFailedAttempts = 0;
                    await _context.SaveChangesAsync();
                    throw new Exception("Bạn đã nhập sai mã xác minh thiết bị quá 5 lần. Mã đã bị hủy, vui lòng đăng nhập lại.");
                }

                int remaining = MaxDeviceOtpAttempts - account.LoginOtpFailedAttempts;
                await _context.SaveChangesAsync();
                throw new Exception($"Mã xác minh thiết bị không chính xác. Bạn còn {remaining} lần thử.");
            }

            // Đúng OTP -> xóa OTP đã dùng
            account.LoginOtp = null;
            account.LoginOtpExpiry = null;
            account.LoginOtpFailedAttempts = 0;
            account.UpdatedAt = DateTime.Now;

            string? newTrustedDeviceToken = null;
            if (trustDevice)
            {
                newTrustedDeviceToken = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
                string tokenHash = ComputeSha256Hex(newTrustedDeviceToken);

                // Dọn thiết bị hết hạn của tài khoản này
                var expiredDevices = await _context.TrustedDevices
                    .Where(td => td.AccountID == account.AccountID && td.ExpiresAt <= DateTime.UtcNow)
                    .ToListAsync();
                if (expiredDevices.Count > 0)
                {
                    _context.TrustedDevices.RemoveRange(expiredDevices);
                }

                _context.TrustedDevices.Add(new TrustedDevice
                {
                    AccountID = account.AccountID,
                    DeviceTokenHash = tokenHash,
                    DeviceName = TrimLength(string.IsNullOrWhiteSpace(deviceName) ? "Trình duyệt web" : deviceName, 200) ?? "Trình duyệt web",
                    IpAddress = TrimLength(ipAddress, 64),
                    CreatedAt = DateTime.UtcNow,
                    LastUsedAt = DateTime.UtcNow,
                    ExpiresAt = DateTime.UtcNow.AddDays(30)
                });
            }

            _context.Accounts.Update(account);
            await _context.SaveChangesAsync();

            string effectiveRole = await ResolveEffectiveRoleAsync(account);
            return await BuildAuthenticatedResponseAsync(account, effectiveRole, newTrustedDeviceToken);
        }

        private async Task IssueAndSendEmailVerificationOtpAsync(Account account)
        {
            string otp = RandomNumberGenerator.GetInt32(100000, 1000000).ToString();
            account.EmailVerificationOtp = otp;
            account.EmailVerificationOtpExpiry = DateTime.UtcNow.AddMinutes(10);
            account.UpdatedAt = DateTime.Now;
            _context.Accounts.Update(account);
            await _context.SaveChangesAsync();

            string subject = "Mã xác minh email đăng ký - RecruitInsight AI";
            string body =
                $"Xin chào,\n\n" +
                $"Cảm ơn bạn đã đăng ký tài khoản tại RecruitInsight AI.\n" +
                $"Mã xác minh email (OTP) của bạn là:\n\n" +
                $"{otp}\n\n" +
                $"Mã có hiệu lực trong 10 phút. Không chia sẻ mã này cho bất kỳ ai.\n\n" +
                $"Trân trọng,\nĐội ngũ RecruitInsight AI";

            var emailResult = await _emailSenderService.SendEmailAsync(account.Email, subject, body, isHtml: false);
            if (!emailResult.IsSuccess)
            {
                throw new Exception("Hệ thống gửi email xác minh đang tạm thời gián đoạn. Vui lòng thử lại sau ít phút.");
            }
        }

        private async Task IssueAndSendNewDeviceOtpAsync(
            Account account,
            string role,
            string? ipAddress,
            string? deviceName)
        {
            string otp = RandomNumberGenerator.GetInt32(100000, 1000000).ToString();
            account.LoginOtp = otp;
            account.LoginOtpExpiry = DateTime.UtcNow.AddMinutes(5);
            account.LoginOtpFailedAttempts = 0;
            account.UpdatedAt = DateTime.Now;
            _context.Accounts.Update(account);
            await _context.SaveChangesAsync();

            string safeIp = string.IsNullOrWhiteSpace(ipAddress) ? "Không xác định" : ipAddress;
            string safeDevice = TrimLength(string.IsNullOrWhiteSpace(deviceName) ? "Trình duyệt mới" : deviceName, 140) ?? "Trình duyệt mới";
            string timeVn = DateTime.UtcNow.AddHours(7).ToString("HH:mm dd/MM/yyyy");

            string subject = $"[Cảnh báo bảo mật] Mã xác minh thiết bị mới ({role}) - RecruitInsight AI";
            string body =
                $"Xin chào,\n\n" +
                $"Hệ thống phát hiện lượt đăng nhập vào tài khoản {role} ({account.Email}) từ một THIẾT BỊ MỚI:\n" +
                $"- Thời gian: {timeVn} (GMT+7)\n" +
                $"- Địa chỉ IP: {safeIp}\n" +
                $"- Thiết bị: {safeDevice}\n\n" +
                $"Nếu đây là bạn, hãy nhập mã xác minh 6 số dưới đây (hiệu lực 5 phút):\n\n" +
                $"{otp}\n\n" +
                $"Nếu KHÔNG PHẢI BẠN, hãy bỏ qua mã này (kẻ lạ không thể vào hệ thống nếu không có mã) và đổi mật khẩu ngay lập tức!\n\n" +
                $"Trân trọng,\nHệ thống bảo mật RecruitInsight AI";

            var emailResult = await _emailSenderService.SendEmailAsync(account.Email, subject, body, isHtml: false);
            if (!emailResult.IsSuccess)
            {
                throw new Exception("Phát hiện đăng nhập từ thiết bị mới nhưng hệ thống gửi email OTP đang gián đoạn. Vui lòng thử lại sau.");
            }
        }

        private async Task<TrustedDevice?> FindValidTrustedDeviceAsync(string accountId, string? rawDeviceToken)
        {
            if (string.IsNullOrWhiteSpace(rawDeviceToken)) return null;
            string tokenHash = ComputeSha256Hex(rawDeviceToken.Trim());
            return await _context.TrustedDevices.FirstOrDefaultAsync(td =>
                td.AccountID == accountId
                && td.DeviceTokenHash == tokenHash
                && td.ExpiresAt > DateTime.UtcNow);
        }

        private async Task<string> ResolveEffectiveRoleAsync(Account account)
        {
            return account.RoleEntity?.Name
                ?? (await _context.Roles.AsNoTracking()
                    .Where(r => r.RoleID == account.RoleID)
                    .Select(r => r.Name)
                    .FirstOrDefaultAsync())
                ?? "Candidate";
        }

        private async Task<LoginResponse> BuildAuthenticatedResponseAsync(
            Account account,
            string effectiveRole,
            string? trustedDeviceToken)
        {
            string fullName = "Quản trị viên";
            if (effectiveRole == "Candidate")
            {
                var candidate = await _context.Candidates.FirstOrDefaultAsync(c => c.AccountID == account.AccountID);
                fullName = candidate?.FullName ?? "Ứng viên";
            }
            else if (effectiveRole == "Recruiter")
            {
                var recruiter = await RecruiterProfileHelper.EnsureRecruiterAsync(_context, account.AccountID);
                fullName = recruiter?.FullName ?? "Nhà tuyển dụng";
            }

            var tokenHandler = new JwtSecurityTokenHandler();
            var key = Encoding.ASCII.GetBytes(_config["Jwt:Key"]!);

            var claims = new List<Claim>
            {
                new Claim(ClaimTypes.NameIdentifier, account.AccountID),
                new Claim(ClaimTypes.Email, account.Email),
                new Claim(ClaimTypes.Role, effectiveRole)
            };

            var tokenDescriptor = new SecurityTokenDescriptor
            {
                Subject = new ClaimsIdentity(claims),
                Expires = DateTime.UtcNow.AddDays(7),
                SigningCredentials = new SigningCredentials(new SymmetricSecurityKey(key), SecurityAlgorithms.HmacSha256Signature),
                Issuer = _config["Jwt:Issuer"],
                Audience = _config["Jwt:Audience"]
            };

            var token = tokenHandler.CreateToken(tokenDescriptor);

            return new LoginResponse
            {
                Token = tokenHandler.WriteToken(token),
                AccountId = account.AccountID,
                Email = account.Email,
                Role = effectiveRole,
                FullName = fullName,
                TrustedDeviceToken = trustedDeviceToken
            };
        }

        public bool IsEmailServiceConfigured()
        {
            string? host = _config["EmailSettings:SmtpHost"];
            string? sender = _config["EmailSettings:SenderEmail"];
            string? username = _config["EmailSettings:Username"];
            string? password = _config["EmailSettings:Password"];
            return !string.IsNullOrWhiteSpace(host)
                && !string.IsNullOrWhiteSpace(sender)
                && !string.IsNullOrWhiteSpace(username)
                && !string.IsNullOrWhiteSpace(password)
                && password.Trim() != "APP_PASSWORD_HERE";
        }

        private static bool FixedTimeEqualsString(string a, string b)
        {
            byte[] aBytes = Encoding.UTF8.GetBytes(a);
            byte[] bBytes = Encoding.UTF8.GetBytes(b);
            if (aBytes.Length != bBytes.Length) return false;
            return CryptographicOperations.FixedTimeEquals(aBytes, bBytes);
        }

        private static string ComputeSha256Hex(string input)
        {
            byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(input));
            return Convert.ToHexString(hash).ToLowerInvariant();
        }

        private static string MaskEmail(string email)
        {
            if (string.IsNullOrWhiteSpace(email) || !email.Contains('@')) return "***";
            var parts = email.Split('@');
            string local = parts[0];
            string visible = local.Length <= 2 ? local[..1] : local[..2];
            return $"{visible}***@{parts[1]}";
        }

        private static string? TrimLength(string? value, int maxLen)
        {
            if (string.IsNullOrWhiteSpace(value)) return null;
            string trimmed = value.Trim();
            return trimmed.Length <= maxLen ? trimmed : trimmed.Substring(0, maxLen);
        }
    }
}
