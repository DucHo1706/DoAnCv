using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace RecruitmentBackend.Models
{
    public class Account
    {
        [Key]
        public string AccountID { get; set; } = Guid.NewGuid().ToString();
        
        [Required]
        [EmailAddress]
        [MaxLength(256)]
        public string Email { get; set; }
        [Required]
        public string PasswordHash { get; set; }
        
        [Required]
        [MaxLength(450)]
        public string RoleID { get; set; } = "3"; // 1: Admin, 2: Recruiter, 3: Candidate

        [ForeignKey(nameof(RoleID))]
        public virtual Role? RoleEntity { get; set; }

        [MaxLength(50)]
        public string Status { get; set; } = "Active"; // Active, Banned
        
        public int AccessFailedCount { get; set; } = 0;
        public DateTime? LockoutEnd { get; set; }
        public string? PasswordResetOtp { get; set; }
        public DateTime? OtpExpiry { get; set; }

        // Xác minh email lần đầu (mặc định true cho tài khoản cũ; đặt false khi ứng viên tự đăng ký mới)
        public bool IsEmailVerified { get; set; } = true;
        [MaxLength(16)]
        public string? EmailVerificationOtp { get; set; }
        public DateTime? EmailVerificationOtpExpiry { get; set; }

        // Xác minh đăng nhập thiết bị mới (2FA Email OTP cho Admin/HR)
        [MaxLength(16)]
        public string? LoginOtp { get; set; }
        public DateTime? LoginOtpExpiry { get; set; }
        public int LoginOtpFailedAttempts { get; set; } = 0;
        
        public DateTime CreatedAt { get; set; } = DateTime.Now;
        public DateTime UpdatedAt { get; set; } = DateTime.Now;
        public virtual Candidate Candidate { get; set; }
        public virtual Recruiter Recruiter { get; set; }
    }
}