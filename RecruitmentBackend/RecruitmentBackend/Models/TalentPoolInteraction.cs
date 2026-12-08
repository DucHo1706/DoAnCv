using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace RecruitmentBackend.Models
{
    public class TalentPoolInteraction
    {
        [Key]
        public string InteractionID { get; set; } = Guid.NewGuid().ToString();

        [Required, MaxLength(450)]
        public string TalentPoolCandidateID { get; set; }
        [ForeignKey(nameof(TalentPoolCandidateID))]
        public virtual TalentPoolCandidate? TalentPoolCandidate { get; set; }

        [MaxLength(450)]
        public string? ApplicationID { get; set; }
        [ForeignKey(nameof(ApplicationID))]
        public virtual Application? Application { get; set; }

        [MaxLength(450)]
        public string? JobID { get; set; }
        [ForeignKey(nameof(JobID))]
        public virtual JobPosting? JobPosting { get; set; }

        [Required]
        public string Type { get; set; }
        public string? Title { get; set; }
        public string? Content { get; set; }
        public int? AiScore { get; set; }
        public string? StatusSnapshot { get; set; }

        [MaxLength(450)]
        public string? CreatedByRecruiterID { get; set; }
        [ForeignKey(nameof(CreatedByRecruiterID))]
        public virtual Recruiter? CreatedByRecruiter { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.Now;
    }
}