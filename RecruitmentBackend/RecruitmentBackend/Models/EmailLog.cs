using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace RecruitmentBackend.Models
{
    public class EmailLog
    {
        [Key]
        public string EmailLogID { get; set; } = Guid.NewGuid().ToString();

        [MaxLength(450)]
        public string? RecruiterID { get; set; }
        [ForeignKey(nameof(RecruiterID))]
        public virtual Recruiter? Recruiter { get; set; }
        
        [MaxLength(450)]
        public string? CandidateID { get; set; }
        [ForeignKey(nameof(CandidateID))]
        public virtual Candidate? Candidate { get; set; }
        
        [MaxLength(450)]
        public string? ApplicationID { get; set; }
        [ForeignKey(nameof(ApplicationID))]
        public virtual Application? Application { get; set; }
        
        [MaxLength(450)]
        public string? JobID { get; set; }
        [ForeignKey(nameof(JobID))]
        public virtual JobPosting? JobPosting { get; set; }
        
        [Required]
        public string RecipientEmail { get; set; } = string.Empty;
        
        [Required]
        public string Subject { get; set; } = string.Empty;
        
        [Required]
        public string Body { get; set; } = string.Empty;
        
        public string? CategoryName { get; set; } // Ngành nghề
        
        public string? JobTitle { get; set; } // Vị trí công việc
        
        public string? CandidateName { get; set; }
        
        public DateTime SentAt { get; set; } = DateTime.Now;
    }
}
