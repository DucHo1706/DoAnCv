using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace RecruitmentBackend.Models
{
    public class TrustedDevice
    {
        [Key]
        public string Id { get; set; } = Guid.NewGuid().ToString();

        [Required]
        [MaxLength(450)]
        public string AccountID { get; set; } = string.Empty;

        [ForeignKey(nameof(AccountID))]
        public virtual Account? Account { get; set; }

        [Required]
        [MaxLength(128)]
        public string DeviceTokenHash { get; set; } = string.Empty;

        [MaxLength(200)]
        public string DeviceName { get; set; } = "Trình duyệt không xác định";

        [MaxLength(64)]
        public string? IpAddress { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime LastUsedAt { get; set; } = DateTime.UtcNow;
        public DateTime ExpiresAt { get; set; } = DateTime.UtcNow.AddDays(30);
    }
}
