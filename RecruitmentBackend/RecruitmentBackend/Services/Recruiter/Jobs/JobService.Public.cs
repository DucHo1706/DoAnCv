using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using RecruitmentBackend.Data;
using RecruitmentBackend.DTOs.Requests;
using RecruitmentBackend.DTOs.Responses;
using RecruitmentBackend.Interfaces;
using RecruitmentBackend.Models;
using System.Globalization;
using System.Text;


namespace RecruitmentBackend.Services
{
    public partial class JobService
    {
        public async Task<PagedResult<JobSummaryDto>> GetPublishedJobsAsync(JobFilterRequest request)
        {
            DateTime today = JobLifecyclePolicy.TodayVietnam;
            // 1. Sử dụng LINQ Join thay vì .Include()
            var query = from j in _context.JobPostings.AsNoTracking()
                        join p in _context.Positions.AsNoTracking() on j.PositionID equals p.PositionID into pj
                        from p in pj.DefaultIfEmpty()
                        join b in _context.Branches.AsNoTracking() on j.BranchID equals b.BranchID into bj
                        from b in bj.DefaultIfEmpty()
                        join c in _context.Categories.AsNoTracking() on (j.CategoryID ?? (p != null ? p.CategoryID : null)) equals c.CategoryID into cj
                        from c in cj.DefaultIfEmpty()
                        join jl in _context.JobLevels.AsNoTracking() on j.JobLevelID equals jl.JobLevelID into jlj
                        from jl in jlj.DefaultIfEmpty()
                        where j.Status == "Published"
                              && (!j.StartDate.HasValue || j.StartDate.Value.Date <= today)
                              && j.Deadline.Date >= today
                        select new { j, p, b, c, jl };

            // 2. Áp dụng các Bộ Lọc cấu trúc (Location, Category, JobLevel, Salary)
            // LƯU Ý: KHÔNG lọc cứng full-phrase Contains(keyword) ở SQL trước khi gọi Python Semantic Search,
            // vì các truy vấn nhiều từ tiếng Việt (VD: "lập trình web React") sẽ bị loại về 0 dòng
            // khiến Semantic Search không bao giờ được chạy.
            if (!string.IsNullOrWhiteSpace(request.Location))
            {
                var loc = request.Location.ToLower().Trim();
                if (loc == "hcm" || loc == "tphcm" || loc == "tp.hcm" ||
                    loc == "hồ chí minh" || loc == "tp. hồ chí minh" ||
                    loc == "thành phố hồ chí minh")
                {
                    query = query.Where(x => x.b != null && (x.b.BranchName.ToLower().Contains("hồ chí minh") || x.b.BranchName.ToLower().Contains("hcm")));
                }
                else if (loc == "hn" || loc == "hà nội")
                {
                    query = query.Where(x => x.b != null && (x.b.BranchName.ToLower().Contains("hà nội") || x.b.BranchName.ToLower().Contains("hn")));
                }
                else if (loc == "dn" || loc == "đà nẵng")
                {
                    query = query.Where(x => x.b != null && (x.b.BranchName.ToLower().Contains("đà nẵng") || x.b.BranchName.ToLower().Contains("dn")));
                }
                else
                {
                    query = query.Where(x => x.b != null && x.b.BranchName.ToLower().Contains(loc));
                }
            }

            // Lọc theo Lĩnh vực công việc (hỗ trợ cả ngành cha lẫn chuyên ngành con)
            if (!string.IsNullOrWhiteSpace(request.CategoryId))
            {
                var allCats = await _context.Categories.AsNoTracking()
                    .Select(c => new { c.CategoryID, c.ParentId })
                    .ToListAsync();
                var matchingCatIds = new HashSet<string> { request.CategoryId };
                bool added;
                do
                {
                    added = false;
                    foreach (var cat in allCats)
                    {
                        if (!string.IsNullOrWhiteSpace(cat.ParentId) && matchingCatIds.Contains(cat.ParentId) && matchingCatIds.Add(cat.CategoryID))
                        {
                            added = true;
                        }
                    }
                } while (added);

                query = query.Where(x =>
                    (x.j.CategoryID != null && matchingCatIds.Contains(x.j.CategoryID)) ||
                    (x.p != null && x.p.CategoryID != null && matchingCatIds.Contains(x.p.CategoryID)));
            }

            // Lọc theo Cấp bậc
            if (!string.IsNullOrWhiteSpace(request.JobLevelId))
            {
                query = query.Where(x => x.j.JobLevelID == request.JobLevelId);
            }

            // Lọc theo Mức lương
            if (request.SalaryMin.HasValue)
            {
                query = query.Where(x => x.j.SalaryMax >= request.SalaryMin.Value || (x.j.SalaryMin == 0 && x.j.SalaryMax == 0));
            }
            if (request.SalaryMax.HasValue)
            {
                query = query.Where(x => x.j.SalaryMin <= request.SalaryMax.Value || (x.j.SalaryMin == 0 && x.j.SalaryMax == 0));
            }

            // Load matched jobs in 1 round-trip (kèm trường hỗ trợ tìm kiếm ngữ nghĩa & fallback từ khóa)
            var rawEntries = await query
                .Select(x => new
                {
                    Dto = new JobSummaryDto
                    {
                        Id = x.j.JobID,
                        Slug = !string.IsNullOrWhiteSpace(x.j.Slug) ? x.j.Slug : x.j.JobID,
                        Title = !string.IsNullOrWhiteSpace(x.j.Title) ? x.j.Title : (x.p != null ? x.p.PositionName : "Vị trí chưa cập nhật"),
                        PositionName = x.p != null ? x.p.PositionName : "Vị trí chưa cập nhật",
                        CategoryName = x.c != null ? x.c.Name : "Khác",
                        JobLevelName = x.jl != null ? x.jl.Name : "",
                        Deadline = x.j.Deadline,
                        Company = "Công Ty AI Recruitment",
                        Salary = (x.j.SalaryMin == 0 && x.j.SalaryMax == 0) ? "Thỏa thuận" : $"{x.j.SalaryMin:N0} - {x.j.SalaryMax:N0} triệu",
                        Location = x.b != null ? x.b.BranchName : "Chưa cập nhật",
                        Type = "Toàn thời gian",
                        UpdatedAt = x.j.ApprovedAt ?? x.j.CreatedAt,
                        Logo = "https://cdn-icons-png.flaticon.com/512/3061/3061341.png",
                        Description = x.j.JobDescription ?? "",
                        Skills = new List<string> { "Đang tuyển dụng" },
                        AiScore = 0,
                        RecommendationType = "Normal",
                        UtilityScore = 0
                    },
                    Requirement = x.j.JobRequirement ?? "",
                    ExtractedSkills = x.j.JDExtractedSkills ?? ""
                })
                .ToListAsync();

            var totalCount = rawEntries.Count;

            if (totalCount == 0)
            {
                return new PagedResult<JobSummaryDto>
                {
                    Items = new List<JobSummaryDto>(),
                    TotalCount = 0,
                    PageIndex = request.PageIndex,
                    PageSize = request.PageSize,
                    IsFallback = false
                };
            }

            List<JobSummaryDto> processedJobs;
            bool isFallback = false;

            if (!string.IsNullOrWhiteSpace(request.Keyword))
            {
                var normalizedKeyword = NormalizeSearchKeyword(request.Keyword);
                var normalizedKeywordAscii = RemoveVietnameseDiacritics(normalizedKeyword);
                var queryTokens = ExtractSearchTokens(normalizedKeyword);
                var queryTokensAscii = queryTokens.Select(RemoveVietnameseDiacritics).Distinct().ToList();

                var searchItems = rawEntries.Select(entry => new DTOs.Requests.SemanticSearchJobItemDto
                {
                    Id = entry.Dto.Id,
                    Text = BuildSemanticJobText(entry.Dto, entry.Requirement, entry.ExtractedSkills)
                }).ToList();

                var searchResults = await _aiService.SearchSemanticAsync(request.Keyword.Trim(), searchItems);

                // Tính điểm khớp từ khóa theo token cho từng job để ưu tiên khớp tiêu đề/kỹ năng
                // và làm fallback trung thực khi Python Semantic Search tạm gián đoạn.
                var scoredEntries = rawEntries.Select(entry =>
                {
                    string titleHeader = $"{entry.Dto.Title} {entry.Dto.PositionName} {entry.Dto.CategoryName} {entry.ExtractedSkills}".ToLowerInvariant();
                    string titleHeaderAscii = RemoveVietnameseDiacritics(titleHeader);
                    string bodyText = $"{entry.Dto.Location} {entry.Dto.Description} {entry.Requirement}".ToLowerInvariant();
                    string bodyTextAscii = RemoveVietnameseDiacritics(bodyText);

                    bool exactTitleMatch = !string.IsNullOrEmpty(normalizedKeyword) &&
                        (titleHeader.Contains(normalizedKeyword, StringComparison.Ordinal) ||
                         titleHeaderAscii.Contains(normalizedKeywordAscii, StringComparison.Ordinal));

                    int titleTokenHits = 0;
                    int bodyTokenHits = 0;
                    for (int i = 0; i < queryTokens.Count; i++)
                    {
                        string tok = queryTokens[i];
                        string tokAscii = i < queryTokensAscii.Count ? queryTokensAscii[i] : RemoveVietnameseDiacritics(tok);
                        if (titleHeader.Contains(tok, StringComparison.Ordinal) || titleHeaderAscii.Contains(tokAscii, StringComparison.Ordinal))
                        {
                            titleTokenHits++;
                        }
                        else if (bodyText.Contains(tok, StringComparison.Ordinal) || bodyTextAscii.Contains(tokAscii, StringComparison.Ordinal))
                        {
                            bodyTokenHits++;
                        }
                    }

                    return new
                    {
                        entry.Dto,
                        ExactTitleMatch = exactTitleMatch,
                        TitleTokenHits = titleTokenHits,
                        BodyTokenHits = bodyTokenHits,
                        TotalTokenHits = titleTokenHits + bodyTokenHits
                    };
                }).ToList();

                if (searchResults != null && searchResults.Count > 0)
                {
                    var scoreMap = new Dictionary<string, double>();
                    foreach (var res in searchResults)
                    {
                        scoreMap[res.Id] = res.Score;
                    }

                    foreach (var item in scoredEntries)
                    {
                        if (scoreMap.TryGetValue(item.Dto.Id, out double score))
                        {
                            item.Dto.AiScore = (int)Math.Clamp(Math.Round(score * 100), 0, 100);
                        }
                    }

                    // Giữ các tin khớp trực tiếp tiêu đề, có điểm ngữ nghĩa đủ cao (>= 45),
                    // hoặc khớp token trong tiêu đề/kỹ năng/mô tả kết hợp tín hiệu ngữ nghĩa.
                    var semanticMatches = scoredEntries
                        .Where(item =>
                            item.ExactTitleMatch ||
                            item.Dto.AiScore >= 45 ||
                            (item.TitleTokenHits > 0 && item.Dto.AiScore >= 20) ||
                            (item.TotalTokenHits >= Math.Min(2, Math.Max(1, queryTokens.Count)) && item.Dto.AiScore >= 25))
                        .OrderByDescending(item => item.ExactTitleMatch)
                        .ThenByDescending(item => item.TitleTokenHits)
                        .ThenByDescending(item => item.Dto.AiScore)
                        .ThenByDescending(item => item.BodyTokenHits)
                        .ThenByDescending(item => item.Dto.UpdatedAt)
                        .Select(item => item.Dto)
                        .ToList();

                    if (semanticMatches.Count > 0)
                    {
                        processedJobs = semanticMatches;
                    }
                    else
                    {
                        // Nếu ngưỡng ngữ nghĩa không chọn được tin nào nhưng vẫn có tin khớp token từ khóa,
                        // fallback sang khớp OR theo token và đánh dấu IsFallback = true.
                        processedJobs = scoredEntries
                            .Where(item => item.ExactTitleMatch || item.TotalTokenHits > 0)
                            .OrderByDescending(item => item.ExactTitleMatch)
                            .ThenByDescending(item => item.TitleTokenHits)
                            .ThenByDescending(item => item.TotalTokenHits)
                            .ThenByDescending(item => item.Dto.AiScore)
                            .ThenByDescending(item => item.Dto.UpdatedAt)
                            .Select(item => item.Dto)
                            .ToList();
                        isFallback = processedJobs.Count > 0;
                    }
                }
                else
                {
                    // Python Semantic Search không khả dụng hoặc trả rỗng -> fallback OR theo token từ khóa
                    isFallback = true;
                    processedJobs = scoredEntries
                        .Where(item => item.ExactTitleMatch || item.TotalTokenHits > 0)
                        .OrderByDescending(item => item.ExactTitleMatch)
                        .ThenByDescending(item => item.TitleTokenHits)
                        .ThenByDescending(item => item.TotalTokenHits)
                        .ThenByDescending(item => item.Dto.UpdatedAt)
                        .Select(item => item.Dto)
                        .ToList();
                }
            }
            else
            {
                processedJobs = rawEntries
                    .Select(e => e.Dto)
                    .OrderByDescending(j => j.UpdatedAt)
                    .ToList();
            }

            // Refactor descriptions to fit search list display preview
            foreach (var job in processedJobs)
            {
                job.Location = NormalizeLocationDisplay(job.Location);
                if (job.Description.Length > 200)
                {
                    job.Description = job.Description.Substring(0, 200) + "...";
                }
            }

            var paginatedJobs = processedJobs
                .Skip((request.PageIndex - 1) * request.PageSize)
                .Take(request.PageSize)
                .ToList();

            return new PagedResult<JobSummaryDto>
            {
                Items = paginatedJobs,
                TotalCount = string.IsNullOrWhiteSpace(request.Keyword) ? totalCount : processedJobs.Count,
                PageIndex = request.PageIndex,
                PageSize = request.PageSize,
                IsFallback = isFallback
            };
        }

        private static readonly HashSet<string> SearchStopWords = new(StringComparer.OrdinalIgnoreCase)
        {
            "địa", "điểm", "tại", "ở", "và", "của", "cho", "với", "là", "các", "những",
            "việc", "làm", "tuyển", "dụng", "công", "ty", "nhân", "viên", "vị", "trí",
            "tìm", "kiếm", "cần", "người", "the", "and", "for", "with", "in", "at", "of", "to", "a", "an"
        };

        private static string NormalizeSearchKeyword(string keyword)
        {
            var raw = keyword.ToLowerInvariant().Trim();
            var cleaned = raw.Replace("địa điểm", " ").Replace("tại", " ").Replace("ở", " ").Trim();
            return string.IsNullOrWhiteSpace(cleaned) ? raw : cleaned;
        }

        private static List<string> ExtractSearchTokens(string normalizedKeyword)
        {
            var rawTokens = normalizedKeyword
                .Split(new[] { ' ', ',', ';', '|', '/', '\\', '-', '_', '(', ')', '[', ']', '.', ':', '\t', '\r', '\n' },
                    StringSplitOptions.RemoveEmptyEntries)
                .Select(t => t.Trim())
                .Where(t => t.Length >= 2)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            var filtered = rawTokens
                .Where(t => !SearchStopWords.Contains(t))
                .ToList();

            return filtered.Count > 0 ? filtered : rawTokens;
        }

        private static string RemoveVietnameseDiacritics(string text)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            var normalized = text.Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder(normalized.Length);
            foreach (char c in normalized)
            {
                var category = CharUnicodeInfo.GetUnicodeCategory(c);
                if (category != UnicodeCategory.NonSpacingMark)
                {
                    sb.Append(c == 'đ' ? 'd' : c == 'Đ' ? 'D' : c);
                }
            }
            return sb.ToString().Normalize(NormalizationForm.FormC);
        }

        private static string BuildSemanticJobText(JobSummaryDto job, string requirement, string extractedSkills)
        {
            string descSnippet = job.Description.Length > 500 ? job.Description.Substring(0, 500) : job.Description;
            string reqSnippet = requirement.Length > 400 ? requirement.Substring(0, 400) : requirement;
            return $"Tiêu đề: {job.Title}. Vị trí: {job.PositionName}. Lĩnh vực: {job.CategoryName}. Cấp bậc: {job.JobLevelName}. Địa điểm: {job.Location}. Kỹ năng: {extractedSkills}. Mô tả: {descSnippet}. Yêu cầu: {reqSnippet}.";
        }

        private static string NormalizeLocationDisplay(string? location)
        {
            if (string.IsNullOrWhiteSpace(location))
            {
                return "Chưa cập nhật";
            }

            var normalized = location.Trim().ToLowerInvariant();
            if (normalized.Contains("hồ chí minh") ||
                normalized == "hcm" || normalized == "tphcm" || normalized == "tp.hcm")
            {
                return "Hồ Chí Minh";
            }

            return location.Trim();
        }

        public async Task<object?> GetPublishedJobByIdAsync(string jobId)
        {
            string lookup = (jobId ?? string.Empty).Trim();
            DateTime today = JobLifecyclePolicy.TodayVietnam;
            await _context.JobPostings
                .Where(j => (j.Slug == lookup || j.JobID == lookup)
                            && j.Status == "Published"
                            && (!j.StartDate.HasValue || j.StartDate.Value.Date <= today)
                            && j.Deadline.Date >= today)
                .ExecuteUpdateAsync(s => s.SetProperty(j => j.ViewCount, j => j.ViewCount + 1));

            var query = from j in _context.JobPostings.AsNoTracking()
                        join p in _context.Positions.AsNoTracking() on j.PositionID equals p.PositionID into pj
                        from p in pj.DefaultIfEmpty()
                        join b in _context.Branches.AsNoTracking() on j.BranchID equals b.BranchID into bj
                        from b in bj.DefaultIfEmpty()
                        join c in _context.Categories.AsNoTracking() on (j.CategoryID ?? (p != null ? p.CategoryID : null)) equals c.CategoryID into cj
                        from c in cj.DefaultIfEmpty()
                        join jl in _context.JobLevels.AsNoTracking() on j.JobLevelID equals jl.JobLevelID into jlj
                        from jl in jlj.DefaultIfEmpty()
                        where (j.Slug == lookup || j.JobID == lookup)
                              && j.Status == "Published"
                              && (!j.StartDate.HasValue || j.StartDate.Value.Date <= today)
                              && j.Deadline.Date >= today
                        select new {
                            id = j.JobID,
                            slug = !string.IsNullOrWhiteSpace(j.Slug) ? j.Slug : j.JobID,
                            title = !string.IsNullOrWhiteSpace(j.Title) ? j.Title : (p != null ? p.PositionName : "Vị trí chưa cập nhật"),
                            positionName = p != null ? p.PositionName : "Vị trí chưa cập nhật",
                            categoryName = c != null ? c.Name : "Khác",
                            jobLevelName = jl != null ? jl.Name : "",
                            company = "Công Ty AI Recruitment", 
                            salary = (j.SalaryMin == 0 && j.SalaryMax == 0) ? "Thỏa thuận" : $"{j.SalaryMin:N0} - {j.SalaryMax:N0} triệu",
                            location = b != null ? b.BranchName : "Chưa cập nhật",
                            type = "Toàn thời gian", 
                            updatedAt = j.ApprovedAt ?? j.CreatedAt,
                            deadline = j.Deadline,
                            maxCandidates = j.MaxCandidates,
                            description = j.JobDescription,
                            requirements = j.JobRequirement,
                            logo = "https://cdn-icons-png.flaticon.com/512/3061/3061341.png",
                            viewCount = j.ViewCount
                        };

            return await query.FirstOrDefaultAsync();
        }

        public async Task<IEnumerable<object>> GetTrendingCategoriesAsync(int limit = 8)
        {
            DateTime today = JobLifecyclePolicy.TodayVietnam;
            // Gom nhóm các công việc đã duyệt theo Lĩnh vực (Category) và đếm số lượng
            var query = await (from j in _context.JobPostings
                               join p in _context.Positions on j.PositionID equals p.PositionID
                               join c in _context.Categories on p.CategoryID equals c.CategoryID
                               where j.Status == "Published"
                                     && (!j.StartDate.HasValue || j.StartDate.Value.Date <= today)
                                     && j.Deadline.Date >= today
                               group j by new { c.CategoryID, c.Name } into g
                               orderby g.Count() descending
                               select new {
                                   id = g.Key.CategoryID,
                                   name = g.Key.Name,
                                   count = g.Count()
                               }).Take(limit).ToListAsync();
            return query;
        }

        public async Task<IEnumerable<JobSummaryDto>> GetTrendingJobsAsync(int limit = 6)
        {
            limit = Math.Clamp(limit, 1, 50);
            DateTime today = JobLifecyclePolicy.TodayVietnam;
            var query = from j in _context.JobPostings
                        join p in _context.Positions on j.PositionID equals p.PositionID into pj
                        from p in pj.DefaultIfEmpty()
                        join b in _context.Branches on j.BranchID equals b.BranchID into bj
                        from b in bj.DefaultIfEmpty()
                        where j.Status == "Published"
                              && (!j.StartDate.HasValue || j.StartDate.Value.Date <= today)
                              && j.Deadline.Date >= today
                        orderby j.ViewCount descending, j.CreatedAt descending
                        select new { j, p, b };

            return await query
                .Take(limit)
                .Select(x => new JobSummaryDto
                {
                    Id = x.j.JobID,
                    Slug = !string.IsNullOrWhiteSpace(x.j.Slug) ? x.j.Slug : x.j.JobID,
                    Title = !string.IsNullOrWhiteSpace(x.j.Title) ? x.j.Title : (x.p != null ? x.p.PositionName : "Vị trí chưa cập nhật"),
                    Company = "Công Ty AI Recruitment", 
                    Salary = (x.j.SalaryMin == 0 && x.j.SalaryMax == 0) ? "Thỏa thuận" : $"{x.j.SalaryMin:N0} - {x.j.SalaryMax:N0} triệu",
                    Location = x.b != null ? x.b.BranchName : "Chưa cập nhật",
                    Type = "Toàn thời gian", 
                    UpdatedAt = x.j.ApprovedAt ?? x.j.CreatedAt,
                    Logo = "https://cdn-icons-png.flaticon.com/512/3061/3061341.png",
                    Description = x.j.JobDescription != null && x.j.JobDescription.Length > 200 
                                    ? x.j.JobDescription.Substring(0, 200) + "..." 
                                    : x.j.JobDescription ?? "",
                    Skills = new List<string> { "Đang tuyển dụng" },
                    AiScore = 0
                })
                .ToListAsync();
        }

        public async Task<IEnumerable<JobSummaryDto>> GetRelatedJobsAsync(string jobId, int limit = 3)
        {
            limit = Math.Clamp(limit, 1, 50);
            string lookup = (jobId ?? string.Empty).Trim();
            var targetJob = await _context.JobPostings.AsNoTracking().FirstOrDefaultAsync(j => j.Slug == lookup || j.JobID == lookup);
            string resolvedJobId = targetJob?.JobID ?? lookup;
            string? categoryId = targetJob?.CategoryID;
            DateTime today = JobLifecyclePolicy.TodayVietnam;

            var query = from j in _context.JobPostings
                        join p in _context.Positions on j.PositionID equals p.PositionID into pj
                        from p in pj.DefaultIfEmpty()
                        join b in _context.Branches on j.BranchID equals b.BranchID into bj
                        from b in bj.DefaultIfEmpty()
                        where j.Status == "Published"
                              && (!j.StartDate.HasValue || j.StartDate.Value.Date <= today)
                              && j.Deadline.Date >= today
                              && j.JobID != resolvedJobId
                        select new { j, p, b };

            if (!string.IsNullOrEmpty(categoryId))
            {
                query = query.OrderByDescending(x => x.j.CategoryID == categoryId)
                             .ThenByDescending(x => x.j.ViewCount);
            }
            else
            {
                query = query.OrderByDescending(x => x.j.ViewCount);
            }

            return await query
                .Take(limit)
                .Select(x => new JobSummaryDto
                {
                    Id = x.j.JobID,
                    Slug = !string.IsNullOrWhiteSpace(x.j.Slug) ? x.j.Slug : x.j.JobID,
                    Title = !string.IsNullOrWhiteSpace(x.j.Title) ? x.j.Title : (x.p != null ? x.p.PositionName : "Vị trí chưa cập nhật"),
                    Company = "Công Ty AI Recruitment", 
                    Salary = (x.j.SalaryMin == 0 && x.j.SalaryMax == 0) ? "Thỏa thuận" : $"{x.j.SalaryMin:N0} - {x.j.SalaryMax:N0} triệu",
                    Location = x.b != null ? x.b.BranchName : "Chưa cập nhật",
                    Type = "Toàn thời gian", 
                    UpdatedAt = x.j.ApprovedAt ?? x.j.CreatedAt,
                    Logo = "https://cdn-icons-png.flaticon.com/512/3061/3061341.png",
                    Description = x.j.JobDescription != null && x.j.JobDescription.Length > 200 
                                    ? x.j.JobDescription.Substring(0, 200) + "..." 
                                    : x.j.JobDescription ?? "",
                    Skills = new List<string> { "Đang tuyển dụng" },
                    AiScore = 0
                })
                .ToListAsync();
        }

        public async Task<bool> SaveJobAsync(string jobId, string accountId)
        {
            var candidate = await _context.Candidates.FirstOrDefaultAsync(c => c.AccountID == accountId);
            if (candidate == null) return false;

            var job = await _context.JobPostings.FindAsync(jobId);
            if (job == null || !JobLifecyclePolicy.IsRecruiting(job)) return false;

            var exists = await _context.SavedJobs.AnyAsync(sj => sj.CandidateID == candidate.CandidateID && sj.JobID == jobId);
            if (exists) return true; // Already saved

            var savedJob = new SavedJob
            {
                CandidateID = candidate.CandidateID,
                JobID = jobId,
                SavedAt = DateTime.Now
            };

            _context.SavedJobs.Add(savedJob);
            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<bool> UnsaveJobAsync(string jobId, string accountId)
        {
            var candidate = await _context.Candidates.FirstOrDefaultAsync(c => c.AccountID == accountId);
            if (candidate == null) return false;

            var savedJob = await _context.SavedJobs.FirstOrDefaultAsync(sj => sj.CandidateID == candidate.CandidateID && sj.JobID == jobId);
            if (savedJob == null) return true; // Already unsaved

            _context.SavedJobs.Remove(savedJob);
            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<IEnumerable<object>> GetSavedJobsAsync(string accountId)
        {
            var candidate = await _context.Candidates.FirstOrDefaultAsync(c => c.AccountID == accountId);
            if (candidate == null) return new List<object>();

            var jobs = await (from sj in _context.SavedJobs
                              join j in _context.JobPostings on sj.JobID equals j.JobID
                              join p in _context.Positions on j.PositionID equals p.PositionID into pj
                              from p in pj.DefaultIfEmpty()
                              join b in _context.Branches on j.BranchID equals b.BranchID into bj
                              from b in bj.DefaultIfEmpty()
                              where sj.CandidateID == candidate.CandidateID && j.Status == "Published"
                              orderby sj.SavedAt descending
                              select new
                              {
                                  id = j.JobID,
                                  description = j.JobDescription,
                                  salaryRange = (j.SalaryMin == 0 && j.SalaryMax == 0) ? "Thỏa thuận" : (j.SalaryMax == 0 ? j.SalaryMin + " triệu" : j.SalaryMin + " - " + j.SalaryMax + " triệu"),
                                  createdAt = j.CreatedAt,
                                  deadline = j.Deadline,
                                  startDate = j.StartDate,
                                  maxCandidates = j.MaxCandidates,
                                  position = p != null ? new { id = p.PositionID, name = p.PositionName } : null,
                                  branch = b != null ? new { id = b.BranchID, name = b.BranchName } : null,
                                  savedAt = sj.SavedAt
                              }).ToListAsync();

            return jobs;
        }

    }
}
