namespace RecruitmentBackend.DTOs.Responses
{
    public class LoginResponse
    {
        public string? Token { get; set; } // Chuỗi JWT để Frontend lưu lại
        public string? AccountId { get; set; }
        public string? Email { get; set; }
        public string? Role { get; set; }
        public string? FullName { get; set; }

        // Trạng thái xác minh bổ sung (khi true thì chưa cấp JWT)
        public bool RequiresEmailVerification { get; set; }
        public bool RequiresDeviceVerification { get; set; }
        public string? MaskedEmail { get; set; }
        public string? Message { get; set; }
        public string? TrustedDeviceToken { get; set; }
    }
}