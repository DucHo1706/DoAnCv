using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace RecruitmentBackend.Models
{
    public class CandidateCV
    {
        [Key]
        public string CVID { get; set; } = Guid.NewGuid().ToString();

        [MaxLength(450)]
        public string CandidateID { get; set; }

        [ForeignKey(nameof(CandidateID))]
        public virtual Candidate? Candidate { get; set; }
        
        public string FilePath { get; set; }
        public string RawText { get; set; }
        public string? ExtractedEmail { get; set; }
        public string? ExtractedPhone { get; set; }
        public string CVExtractedSkills { get; set; }
        public string? Degree { get; set; }
        public string? Major { get; set; }
        public string? University { get; set; }
        public double? YearsOfExperience { get; set; }
        public string? Certificates { get; set; } // Lưu chuỗi JSON
        public string? SourceType { get; set; }

        [MaxLength(450)]
        public string? SourceDocumentId { get; set; }

        [ForeignKey(nameof(SourceDocumentId))]
        public virtual CvBuilderDocument? SourceDocument { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.Now;
    }
}
