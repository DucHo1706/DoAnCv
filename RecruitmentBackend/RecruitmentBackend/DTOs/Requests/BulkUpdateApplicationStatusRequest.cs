namespace RecruitmentBackend.DTOs.Requests
{
    public class BulkUpdateApplicationStatusRequest
    {
        public List<string> ApplicationIds { get; set; } = new();
        public string Status { get; set; } = string.Empty;
        public string? ReasonType { get; set; }
        public string? Note { get; set; }
    }
}
