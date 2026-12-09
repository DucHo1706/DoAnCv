using Microsoft.EntityFrameworkCore;
using RecruitmentBackend.Models;

namespace RecruitmentBackend.Data
{
    public class AppDbContext : DbContext
    {
        public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

        // 1. Module Account
        public DbSet<Account> Accounts { get; set; }
        public DbSet<TrustedDevice> TrustedDevices { get; set; }
        public DbSet<Candidate> Candidates { get; set; }
        public DbSet<Recruiter> Recruiters { get; set; }
        public DbSet<RecruiterBranch> RecruiterBranches { get; set; }

        // 2. Module System
        public DbSet<Branch> Branches { get; set; }
        public DbSet<Category> Categories { get; set; }
        public DbSet<JobLevel> JobLevels { get; set; }
        public DbSet<Position> Positions { get; set; }
        public DbSet<Skill> Skills { get; set; }
        public DbSet<SkillAlias> SkillAliases { get; set; }

        // 3. Module Recruitment
        public DbSet<JobPosting> JobPostings { get; set; }
        public DbSet<CandidateCV> CandidateCVs { get; set; }
        public DbSet<CandidateCvDomain> CandidateCvDomains { get; set; }
        public DbSet<CvBuilderDocument> CvBuilderDocuments { get; set; }
        public DbSet<Application> Applications { get; set; }
        public DbSet<ApplicationStatusHistory> ApplicationStatusHistories { get; set; }
        public DbSet<AIEvaluation> AIEvaluations { get; set; }
        public DbSet<JobCriterion> JobCriteria { get; set; }
        public DbSet<CriterionGroup> CriterionGroups { get; set; }
        public DbSet<ChatMessage> ChatMessages { get; set; }
        public DbSet<TalentPoolCandidate> TalentPoolCandidates { get; set; }
        public DbSet<TalentPoolInteraction> TalentPoolInteractions { get; set; }
        public DbSet<InterviewSchedule> InterviewSchedules { get; set; }
        public DbSet<EmailLog> EmailLogs { get; set; }
        public DbSet<Notification> Notifications { get; set; }
        public DbSet<SavedJob> SavedJobs { get; set; }
        public DbSet<AuditLog> AuditLogs { get; set; }
        public DbSet<Role> Roles { get; set; }
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // 1. Account & Role Normalization + Unique Constraints
            modelBuilder.Entity<Role>()
                .Property(r => r.Name)
                .HasMaxLength(100);
            modelBuilder.Entity<Role>()
                .HasIndex(r => r.Name)
                .IsUnique();

            modelBuilder.Entity<Account>()
                .Property(a => a.Email)
                .HasMaxLength(256);
            modelBuilder.Entity<Account>()
                .HasIndex(a => a.Email)
                .IsUnique();
            modelBuilder.Entity<Account>()
                .HasOne(a => a.RoleEntity)
                .WithMany(r => r.Accounts)
                .HasForeignKey(a => a.RoleID)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<TrustedDevice>()
                .HasOne(td => td.Account)
                .WithMany()
                .HasForeignKey(td => td.AccountID)
                .OnDelete(DeleteBehavior.Cascade);
            modelBuilder.Entity<TrustedDevice>()
                .HasIndex(td => new { td.AccountID, td.DeviceTokenHash })
                .IsUnique();

            // Chặn xóa cứng Account kéo theo xóa hồ sơ Candidate/Recruiter (tránh Multiple Cascade Paths)
            modelBuilder.Entity<Candidate>()
                .HasOne(c => c.Account)
                .WithOne(a => a.Candidate)
                .HasForeignKey<Candidate>(c => c.AccountID)
                .OnDelete(DeleteBehavior.Restrict);
            modelBuilder.Entity<Recruiter>()
                .HasOne(r => r.Account)
                .WithOne(a => a.Recruiter)
                .HasForeignKey<Recruiter>(r => r.AccountID)
                .OnDelete(DeleteBehavior.Restrict);

            // Cấu hình Khóa chính phức hợp (Composite Key) cho bảng trung gian HR - Chi Nhánh
            modelBuilder.Entity<RecruiterBranch>()
                .HasKey(rb => new { rb.RecruiterID, rb.BranchID });
            modelBuilder.Entity<RecruiterBranch>()
                .HasOne(rb => rb.Recruiter)
                .WithMany(r => r.RecruiterBranches)
                .HasForeignKey(rb => rb.RecruiterID)
                .OnDelete(DeleteBehavior.Cascade);
            modelBuilder.Entity<RecruiterBranch>()
                .HasOne(rb => rb.Branch)
                .WithMany()
                .HasForeignKey(rb => rb.BranchID)
                .OnDelete(DeleteBehavior.Restrict);
            modelBuilder.Entity<RecruiterBranch>()
                .HasIndex(rb => rb.BranchID);

            modelBuilder.Entity<Position>()
                .HasOne(p => p.Category)
                .WithMany(c => c.Positions)
                .HasForeignKey(p => p.CategoryID)
                .OnDelete(DeleteBehavior.Restrict);

            // Liên kết Application với JobPosting & CandidateCV (Restrict để bảo vệ dữ liệu ứng tuyển và tránh MSG 1785)
            modelBuilder.Entity<Application>()
                .HasOne(a => a.JobPosting)
                .WithMany()
                .HasForeignKey(a => a.JobID)
                .OnDelete(DeleteBehavior.Restrict);
            modelBuilder.Entity<Application>()
                .HasOne(a => a.CandidateCV)
                .WithMany()
                .HasForeignKey(a => a.CVID)
                .OnDelete(DeleteBehavior.Restrict);

            // Liên kết 1-1 giữa Application và AIEvaluation
            modelBuilder.Entity<Application>()
                .HasOne(a => a.AIEvaluation)
                .WithOne()
                .HasForeignKey<AIEvaluation>(ai => ai.ApplicationID)
                .OnDelete(DeleteBehavior.Cascade); // Nếu xóa đơn ứng tuyển thì tự động xóa luôn kết quả đánh giá AI

            modelBuilder.Entity<CandidateCvDomain>()
                .HasIndex(x => new { x.CVID, x.Domain })
                .IsUnique();

            modelBuilder.Entity<CandidateCvDomain>()
                .Property(x => x.Confidence)
                .HasPrecision(5, 2);

            modelBuilder.Entity<TalentPoolCandidate>()
                .Property(x => x.ExpectedSalary)
                .HasPrecision(18, 2);

            modelBuilder.Entity<CandidateCvDomain>()
                .HasOne(x => x.CandidateCV)
                .WithMany()
                .HasForeignKey(x => x.CVID)
                .OnDelete(DeleteBehavior.Cascade);

            // Liên kết 1-1 giữa Application và InterviewSchedule
            modelBuilder.Entity<Application>()
                .HasOne(a => a.InterviewSchedule)
                .WithOne(isched => isched.Application)
                .HasForeignKey<InterviewSchedule>(isched => isched.ApplicationID)
                .OnDelete(DeleteBehavior.Cascade);
            modelBuilder.Entity<Category>()
                .HasOne(c => c.ParentCategory)
                .WithMany(c => c.SubCategories)
                .HasForeignKey(c => c.ParentId)
                .OnDelete(DeleteBehavior.Restrict);
            modelBuilder.Entity<JobLevel>()
                .HasOne(l => l.ParentLevel)
                .WithMany(l => l.SubLevels)
                .HasForeignKey(l => l.ParentId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<TalentPoolCandidate>()
                .HasIndex(talentPoolCandidate => talentPoolCandidate.CandidateID)
                .IsUnique(false);
            modelBuilder.Entity<TalentPoolCandidate>()
                .HasIndex(talentPoolCandidate => new { talentPoolCandidate.RecruiterID, talentPoolCandidate.CandidateID })
                .IsUnique()
                .HasFilter("[RecruiterID] IS NOT NULL");

            // Tạo Index tối ưu hóa truy vấn tìm kiếm/lọc thống kê (Performance Optimization)
            modelBuilder.Entity<JobPosting>()
                .HasIndex(j => j.Status);
            modelBuilder.Entity<CriterionGroup>()
                .HasIndex(group => group.Name)
                .IsUnique();
            modelBuilder.Entity<CriterionGroup>().HasData(
                new CriterionGroup { CriterionGroupID = "criterion-skill", Name = "Kỹ năng", EvaluationMode = "SKILL", DisplayOrder = 10, CreatedAt = new DateTime(2026, 1, 1), UpdatedAt = new DateTime(2026, 1, 1) },
                new CriterionGroup { CriterionGroupID = "criterion-total-experience", Name = "Tổng kinh nghiệm liên quan", EvaluationMode = "TOTAL_EXPERIENCE", DisplayOrder = 20, CreatedAt = new DateTime(2026, 1, 1), UpdatedAt = new DateTime(2026, 1, 1) },
                new CriterionGroup { CriterionGroupID = "criterion-skill-experience", Name = "Kinh nghiệm theo kỹ năng", EvaluationMode = "SKILL_EXPERIENCE", DisplayOrder = 30, CreatedAt = new DateTime(2026, 1, 1), UpdatedAt = new DateTime(2026, 1, 1) },
                new CriterionGroup { CriterionGroupID = "criterion-education", Name = "Học vấn", EvaluationMode = "EDUCATION", DisplayOrder = 40, CreatedAt = new DateTime(2026, 1, 1), UpdatedAt = new DateTime(2026, 1, 1) },
                new CriterionGroup { CriterionGroupID = "criterion-certification", Name = "Chứng chỉ", EvaluationMode = "CERTIFICATION", DisplayOrder = 50, CreatedAt = new DateTime(2026, 1, 1), UpdatedAt = new DateTime(2026, 1, 1) },
                new CriterionGroup { CriterionGroupID = "criterion-language", Name = "Ngoại ngữ", EvaluationMode = "LANGUAGE", DisplayOrder = 60, CreatedAt = new DateTime(2026, 1, 1), UpdatedAt = new DateTime(2026, 1, 1) },
                new CriterionGroup { CriterionGroupID = "criterion-location", Name = "Địa điểm / hình thức làm việc", EvaluationMode = "LOCATION_WORK_MODE", DisplayOrder = 70, CreatedAt = new DateTime(2026, 1, 1), UpdatedAt = new DateTime(2026, 1, 1) },
                new CriterionGroup { CriterionGroupID = "criterion-custom", Name = "Tiêu chí riêng", EvaluationMode = "CUSTOM", DisplayOrder = 80, CreatedAt = new DateTime(2026, 1, 1), UpdatedAt = new DateTime(2026, 1, 1) }
            );
            modelBuilder.Entity<JobPosting>()
                .HasIndex(j => j.CreatedAt);
            modelBuilder.Entity<JobPosting>()
                .HasIndex(j => j.Slug)
                .IsUnique()
                .HasFilter("[Slug] IS NOT NULL");
            modelBuilder.Entity<JobPosting>()
                .Property(j => j.RecruiterID)
                .HasMaxLength(450);
            modelBuilder.Entity<JobPosting>()
                .Property(j => j.BranchID)
                .HasMaxLength(450);
            modelBuilder.Entity<JobPosting>()
                .Property(j => j.PositionID)
                .HasMaxLength(450);
            modelBuilder.Entity<JobPosting>()
                .HasIndex(j => j.RecruiterID);
            modelBuilder.Entity<JobPosting>()
                .HasIndex(j => j.BranchID);
            modelBuilder.Entity<JobPosting>()
                .HasIndex(j => j.PositionID);
            modelBuilder.Entity<JobPosting>()
                .HasOne(j => j.Recruiter)
                .WithMany()
                .HasForeignKey(j => j.RecruiterID)
                .OnDelete(DeleteBehavior.Restrict);
            modelBuilder.Entity<JobPosting>()
                .HasOne(j => j.Position)
                .WithMany()
                .HasForeignKey(j => j.PositionID)
                .OnDelete(DeleteBehavior.Restrict);
            modelBuilder.Entity<JobPosting>()
                .HasOne(j => j.Branch)
                .WithMany()
                .HasForeignKey(j => j.BranchID)
                .OnDelete(DeleteBehavior.Restrict);
            modelBuilder.Entity<JobPosting>()
                .HasOne(j => j.ApprovedByAccount)
                .WithMany()
                .HasForeignKey(j => j.ApprovedBy)
                .OnDelete(DeleteBehavior.SetNull);
            modelBuilder.Entity<JobPosting>()
                .HasOne(j => j.Category)
                .WithMany()
                .HasForeignKey(j => j.CategoryID)
                .OnDelete(DeleteBehavior.SetNull);
            modelBuilder.Entity<JobPosting>()
                .HasOne(j => j.JobLevel)
                .WithMany()
                .HasForeignKey(j => j.JobLevelID)
                .OnDelete(DeleteBehavior.SetNull);

            modelBuilder.Entity<JobCriterion>()
                .HasOne(jc => jc.CriterionGroup)
                .WithMany()
                .HasForeignKey(jc => jc.CriterionGroupId)
                .OnDelete(DeleteBehavior.SetNull);

            modelBuilder.Entity<Application>()
                .HasIndex(a => a.AppliedAt);
            modelBuilder.Entity<Application>()
                .HasIndex(a => new { a.JobID, a.Status });

            modelBuilder.Entity<ApplicationStatusHistory>()
                .HasOne(history => history.Application)
                .WithMany(application => application.StatusHistory)
                .HasForeignKey(history => history.ApplicationID)
                .OnDelete(DeleteBehavior.Cascade);
            modelBuilder.Entity<ApplicationStatusHistory>()
                .HasOne(history => history.ChangedByAccount)
                .WithMany()
                .HasForeignKey(history => history.ChangedByAccountID)
                .OnDelete(DeleteBehavior.SetNull);
            modelBuilder.Entity<ApplicationStatusHistory>()
                .HasIndex(history => new { history.ApplicationID, history.ChangedAtUtc });
            modelBuilder.Entity<ApplicationStatusHistory>()
                .HasIndex(history => new { history.ChangedAtUtc, history.ToStatus });

            modelBuilder.Entity<CandidateCV>()
                .HasOne(cv => cv.Candidate)
                .WithMany()
                .HasForeignKey(cv => cv.CandidateID)
                .OnDelete(DeleteBehavior.Restrict);
            modelBuilder.Entity<CandidateCV>()
                .HasOne(cv => cv.SourceDocument)
                .WithMany()
                .HasForeignKey(cv => cv.SourceDocumentId)
                .OnDelete(DeleteBehavior.SetNull);
            modelBuilder.Entity<CandidateCV>()
                .HasIndex(cv => cv.CandidateID);

            modelBuilder.Entity<CvBuilderDocument>()
                .HasOne(document => document.Candidate)
                .WithMany()
                .HasForeignKey(document => document.CandidateID)
                .OnDelete(DeleteBehavior.Restrict);
            modelBuilder.Entity<CvBuilderDocument>()
                .HasIndex(document => new { document.CandidateID, document.UpdatedAt });
            modelBuilder.Entity<CvBuilderDocument>()
                .Property(document => document.ContentJson)
                .HasColumnType("nvarchar(max)");
            modelBuilder.Entity<CvBuilderDocument>()
                .Property(document => document.SettingsJson)
                .HasColumnType("nvarchar(max)");

            modelBuilder.Entity<TalentPoolCandidate>()
                .HasOne(tp => tp.Candidate)
                .WithMany()
                .HasForeignKey(tp => tp.CandidateID)
                .OnDelete(DeleteBehavior.Restrict);
            modelBuilder.Entity<TalentPoolCandidate>()
                .HasOne(tp => tp.Recruiter)
                .WithMany()
                .HasForeignKey(tp => tp.RecruiterID)
                .OnDelete(DeleteBehavior.SetNull);
            modelBuilder.Entity<TalentPoolCandidate>()
                .HasOne(tp => tp.LatestCV)
                .WithMany()
                .HasForeignKey(tp => tp.LatestCVID)
                .OnDelete(DeleteBehavior.SetNull);

            modelBuilder.Entity<TalentPoolInteraction>()
                .HasOne(i => i.TalentPoolCandidate)
                .WithMany()
                .HasForeignKey(i => i.TalentPoolCandidateID)
                .OnDelete(DeleteBehavior.Cascade);
            modelBuilder.Entity<TalentPoolInteraction>()
                .HasOne(i => i.Application)
                .WithMany()
                .HasForeignKey(i => i.ApplicationID)
                .OnDelete(DeleteBehavior.SetNull);
            modelBuilder.Entity<TalentPoolInteraction>()
                .HasOne(i => i.JobPosting)
                .WithMany()
                .HasForeignKey(i => i.JobID)
                .OnDelete(DeleteBehavior.SetNull);
            modelBuilder.Entity<TalentPoolInteraction>()
                .HasOne(i => i.CreatedByRecruiter)
                .WithMany()
                .HasForeignKey(i => i.CreatedByRecruiterID)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<EmailLog>()
                .HasOne(e => e.Recruiter)
                .WithMany()
                .HasForeignKey(e => e.RecruiterID)
                .OnDelete(DeleteBehavior.SetNull);
            modelBuilder.Entity<EmailLog>()
                .HasOne(e => e.Candidate)
                .WithMany()
                .HasForeignKey(e => e.CandidateID)
                .OnDelete(DeleteBehavior.SetNull);
            modelBuilder.Entity<EmailLog>()
                .HasOne(e => e.Application)
                .WithMany()
                .HasForeignKey(e => e.ApplicationID)
                .OnDelete(DeleteBehavior.SetNull);
            modelBuilder.Entity<EmailLog>()
                .HasOne(e => e.JobPosting)
                .WithMany()
                .HasForeignKey(e => e.JobID)
                .OnDelete(DeleteBehavior.SetNull);
            modelBuilder.Entity<EmailLog>()
                .HasIndex(e => e.RecruiterID);
            modelBuilder.Entity<EmailLog>()
                .HasIndex(e => e.SentAt);

            modelBuilder.Entity<AuditLog>()
                .HasOne(al => al.Account)
                .WithMany()
                .HasForeignKey(al => al.AccountID)
                .OnDelete(DeleteBehavior.SetNull);
            modelBuilder.Entity<AuditLog>()
                .HasIndex(al => al.AccountID);
            modelBuilder.Entity<AuditLog>()
                .HasIndex(al => al.CreatedAt);

            modelBuilder.Entity<SavedJob>()
                .HasIndex(sj => new { sj.CandidateID, sj.JobID })
                .IsUnique();

            modelBuilder.Entity<Skill>()
                .HasIndex(s => s.Name)
                .IsUnique();

            modelBuilder.Entity<Notification>()
                .HasIndex(n => new { n.AccountID, n.IsRead, n.CreatedAt });

            // Cấu hình Kiểu Dữ liệu Decimal Precision chuẩn cho SQL Server / PostgreSQL
            modelBuilder.Entity<AIEvaluation>()
                .Property(e => e.FitScore)
                .HasColumnType("decimal(18,2)");

            modelBuilder.Entity<AIEvaluation>()
                .Property(e => e.WhiteboxScore)
                .HasColumnType("decimal(18,2)");

            modelBuilder.Entity<AIEvaluation>()
                .Property(e => e.BlackboxScore)
                .HasColumnType("decimal(18,2)");

            modelBuilder.Entity<JobPosting>()
                .Property(j => j.SalaryMin)
                .HasColumnType("decimal(18,2)");

            modelBuilder.Entity<JobPosting>()
                .Property(j => j.SalaryMax)
                .HasColumnType("decimal(18,2)");

            modelBuilder.Entity<JobPosting>()
                .HasOne(job => job.RepostedFromJob)
                .WithMany(job => job.RepostedJobs)
                .HasForeignKey(job => job.RepostedFromJobID)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<SkillAlias>()
                .HasOne(alias => alias.Skill)
                .WithMany(skill => skill.Aliases)
                .HasForeignKey(alias => alias.SkillID)
                .OnDelete(DeleteBehavior.Cascade);
            modelBuilder.Entity<SkillAlias>()
                .HasIndex(alias => alias.NormalizedAlias)
                .IsUnique();
            modelBuilder.Entity<SkillAlias>()
                .HasIndex(alias => alias.SkillID);

            modelBuilder.Entity<JobPosting>()
                .HasIndex(job => new { job.CampaignGroupID, job.RecruitmentRound })
                .IsUnique()
                .HasFilter("[CampaignGroupID] IS NOT NULL");

            // Seed 3 vai trò mặc định (giữ nguyên dữ liệu như bản in-memory cũ)
            var seedCreatedAt = new DateTime(2026, 1, 1);
            modelBuilder.Entity<Role>().HasData(
                new Role
                {
                    RoleID = "1",
                    Name = "Admin",
                    Description = "Quản trị viên toàn quyền hệ thống tuyển dụng & AI",
                    PermissionsRaw = "manage_users,approve_jobs,publish_close_jobs,manage_roles,view_audit_logs,manage_branches,view_reports,train_ai_models",
                    CreatedAt = seedCreatedAt
                },
                new Role
                {
                    RoleID = "2",
                    Name = "Recruiter",
                    Description = "Nhà tuyển dụng (Trưởng phòng / Chuyên viên HR)",
                    PermissionsRaw = "create_jobs,publish_close_jobs,view_candidates,view_ai_scores,send_interview_emails,manage_talent_pool",
                    CreatedAt = seedCreatedAt
                },
                new Role
                {
                    RoleID = "3",
                    Name = "Candidate",
                    Description = "Ứng viên tìm việc & nộp hồ sơ CV",
                    PermissionsRaw = "apply_jobs,view_jobs,manage_profile,use_chatbot",
                    CreatedAt = seedCreatedAt
                }
            );
        }
    }
}
