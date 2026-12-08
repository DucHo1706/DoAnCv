using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace RecruitmentBackend.Models
{
    public class RecruiterBranch
    {
        [MaxLength(450)]
        public string RecruiterID { get; set; } = string.Empty;

        [ForeignKey(nameof(RecruiterID))]
        public virtual Recruiter? Recruiter { get; set; }

        [MaxLength(450)]
        public string BranchID { get; set; } = string.Empty;

        [ForeignKey(nameof(BranchID))]
        public virtual Branch? Branch { get; set; }
    }
}