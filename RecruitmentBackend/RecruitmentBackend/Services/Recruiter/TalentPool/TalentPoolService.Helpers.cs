using Microsoft.EntityFrameworkCore;
using RecruitmentBackend.Constants;
using RecruitmentBackend.Data;
using RecruitmentBackend.DTOs.Requests;
using RecruitmentBackend.DTOs.Responses;
using RecruitmentBackend.Interfaces;
using RecruitmentBackend.Models;
using System.Security.Claims;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;


namespace RecruitmentBackend.Services
{
    public partial class TalentPoolService
    {
        private static List<string> NormalizeSourcingValues(IEnumerable<string>? values)
        {
            return (values ?? Array.Empty<string>())
                .Where(value => string.IsNullOrWhiteSpace(value) == false)
                .Select(value => value.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Take(30)
                .ToList();
        }

        private async Task<(List<string> Domains, List<string> Positions)> InferCandidateContextAsync(string candidateId)
        {
            var cvRows = await _context.CandidateCVs.AsNoTracking()
                .Where(item => item.CandidateID == candidateId)
                .OrderByDescending(item => item.CreatedAt)
                .Select(item => new { item.CVID, item.Major })
                .ToListAsync();
            var cvIds = cvRows.Select(item => item.CVID).ToList();
            var domains = await _context.CandidateCvDomains.AsNoTracking()
                .Where(item => cvIds.Contains(item.CVID))
                .Select(item => item.Domain)
                .Where(item => item != null && item != "")
                .Distinct()
                .ToListAsync();
            var latestMajor = cvRows.Select(item => item.Major).FirstOrDefault(item => string.IsNullOrWhiteSpace(item) == false);
            if (domains.Count == 0 && string.IsNullOrWhiteSpace(latestMajor) == false)
            {
                domains.Add(latestMajor!.Trim());
            }
            var positions = await (
                from application in _context.Applications.AsNoTracking()
                join job in _context.JobPostings.AsNoTracking() on application.JobID equals job.JobID
                join position in _context.Positions.AsNoTracking() on job.PositionID equals position.PositionID
                where cvIds.Contains(application.CVID)
                select position.PositionName
            ).Where(item => item != null && item != "").Distinct().ToListAsync();
            return (domains, positions);
        }

        private static bool HasJsonItems(string? json)
        {
            if (string.IsNullOrWhiteSpace(json)) return false;
            try
            {
                var values = JsonSerializer.Deserialize<List<string>>(json);
                return values?.Any(value => string.IsNullOrWhiteSpace(value) == false) == true;
            }
            catch
            {
                return false;
            }
        }

        private static string? GetPublicLocation(string? address)
        {
            if (string.IsNullOrWhiteSpace(address)) return null;
            // Chỉ hiển thị cấp thành phố/tỉnh khi ứng viên chưa cho phép liên hệ,
            // tránh lộ địa chỉ cá nhân chi tiết trong kết quả tìm kiếm.
            var parts = address.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            return parts.Length == 0 ? null : parts[^1];
        }

        private async Task<List<string>> BuildCandidateSkillsAsync(TalentPoolCandidate poolCandidate)
        {
            var candidateSkills = ExtractSkillNames(poolCandidate.HighlightSkillsJson);

            if (string.IsNullOrWhiteSpace(poolCandidate.LatestCVID) == false)
            {
                var latestCv = await _context.CandidateCVs
                    .AsNoTracking()
                    .Where(item => item.CVID == poolCandidate.LatestCVID)
                    .Select(item => new { CVExtractedSkills = item.CVExtractedSkills ?? string.Empty })
                    .FirstOrDefaultAsync();

                if (latestCv != null)
                {
                    AddSkills(candidateSkills, ExtractSkillNames(latestCv.CVExtractedSkills));
                }
            }

            var latestAiEvaluation = await (
                from evaluation in _context.AIEvaluations
                join application in _context.Applications
                    on evaluation.ApplicationID equals application.ApplicationID
                join cv in _context.CandidateCVs
                    on application.CVID equals cv.CVID
                where cv.CandidateID == poolCandidate.CandidateID
                orderby evaluation.EvaluatedAt descending
                select new { MatchedSkills = evaluation.MatchedSkills ?? string.Empty }
            ).FirstOrDefaultAsync();

            if (latestAiEvaluation != null)
            {
                AddSkills(candidateSkills, ExtractSkillNames(latestAiEvaluation.MatchedSkills));
            }

            return candidateSkills;
        }

        private async Task SyncTalentPoolSkillsIfNeededAsync(TalentPoolCandidate poolCandidate, List<string> candidateSkills)
        {
            string serializedSkills = SerializeSkills(candidateSkills);
            string currentSerializedSkills = SerializeSkills(ExtractSkillNames(poolCandidate.HighlightSkillsJson));

            if (serializedSkills != currentSerializedSkills)
            {
                poolCandidate.HighlightSkillsJson = serializedSkills;
                poolCandidate.LastUpdatedAt = DateTime.Now;

                await _context.SaveChangesAsync();
            }
        }

        private void AddSkills(List<string> targetSkills, List<string> newSkills)
        {
            foreach (string skill in newSkills)
            {
                if (string.IsNullOrWhiteSpace(skill) == true)
                {
                    continue;
                }

                string cleanedSkill = skill.Trim();

                if (HasSkill(targetSkills, cleanedSkill) == false)
                {
                    targetSkills.Add(cleanedSkill);
                }
            }
        }

        private bool HasSkill(List<string> skills, string skill)
        {
            string normalizedSkill = NormalizeSkill(skill);

            foreach (string existingSkill in skills)
            {
                if (NormalizeSkill(existingSkill) == normalizedSkill)
                {
                    return true;
                }
            }

            return false;
        }

        private string SerializeSkills(List<string> skills)
        {
            var cleanSkills = new List<string>();

            foreach (string skill in skills)
            {
                if (string.IsNullOrWhiteSpace(skill) == true)
                {
                    continue;
                }

                string cleanedSkill = skill.Trim();

                if (HasSkill(cleanSkills, cleanedSkill) == false)
                {
                    cleanSkills.Add(cleanedSkill);
                }
            }

            return JsonSerializer.Serialize(cleanSkills);
        }

        private List<string> ExtractSkillNames(string sourceText)
        {
            var skills = new List<string>();

            if (string.IsNullOrWhiteSpace(sourceText) == true)
            {
                return skills;
            }

            try
            {
                var jsonDocument = JsonDocument.Parse(sourceText);

                if (jsonDocument.RootElement.ValueKind == JsonValueKind.Array)
                {
                    foreach (var item in jsonDocument.RootElement.EnumerateArray())
                    {
                        string skillName = "";

                        if (item.ValueKind == JsonValueKind.String)
                        {
                            skillName = item.GetString();
                        }

                        if (item.ValueKind == JsonValueKind.Object)
                        {
                            if (item.TryGetProperty("name", out var nameProperty) == true)
                            {
                                skillName = nameProperty.GetString();
                            }

                            if (string.IsNullOrWhiteSpace(skillName) == true
                                && item.TryGetProperty("skillName", out var skillNameProperty) == true)
                            {
                                skillName = skillNameProperty.GetString();
                            }

                            if (string.IsNullOrWhiteSpace(skillName) == true
                                && item.TryGetProperty("skill", out var skillProperty) == true)
                            {
                                skillName = skillProperty.GetString();
                            }
                        }

                        if (string.IsNullOrWhiteSpace(skillName) == false)
                        {
                            string cleanedSkill = skillName.Trim();

                            if (HasSkill(skills, cleanedSkill) == false)
                            {
                                skills.Add(cleanedSkill);
                            }
                        }
                    }

                    return skills;
                }
            }
            catch
            {
            }

            var separators = new char[] { ',', ';', '\n', '\r', '|', '/', '\\' };
            var rawItems = sourceText.Split(separators, StringSplitOptions.RemoveEmptyEntries);

            foreach (string rawItem in rawItems)
            {
                string skillName = rawItem.Trim();

                if (skillName.Length > 0 && HasSkill(skills, skillName) == false)
                {
                    skills.Add(skillName);
                }
            }

            return skills;
        }

        private string NormalizeSkill(string skill)
        {
            if (string.IsNullOrWhiteSpace(skill) == true)
            {
                return "";
            }

            string normalized = skill.Trim().ToLowerInvariant()
                .Replace("c#", "csharp")
                .Replace(".net", "dotnet")
                .Replace("node.js", "nodejs")
                .Replace("react.js", "reactjs")
                .Normalize(NormalizationForm.FormD);

            var builder = new StringBuilder(normalized.Length);
            foreach (char character in normalized)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(character) != UnicodeCategory.NonSpacingMark)
                {
                    builder.Append(char.IsLetterOrDigit(character) ? character : ' ');
                }
            }

            return Regex.Replace(builder.ToString(), @"\s+", " ").Trim();
        }

        private bool AreSkillsEquivalent(string firstSkill, string secondSkill)
        {
            string first = NormalizeSkill(firstSkill);
            string second = NormalizeSkill(secondSkill);

            if (first.Length == 0 || second.Length == 0)
            {
                return false;
            }

            if (first == second)
            {
                return true;
            }

            // Cho phép ASP.NET khớp ASP.NET Core, nhưng không dùng contains cho
            // kỹ năng một ký tự như C/R để tránh kết quả dương tính giả.
            return first.Length >= 3 && second.Length >= 3
                && (ContainsNormalizedPhrase(first, second) || ContainsNormalizedPhrase(second, first));
        }

        private bool ContainsSkill(string sourceText, string skill)
        {
            string normalizedSource = NormalizeSkill(sourceText);
            string normalizedSkill = NormalizeSkill(skill);

            return normalizedSkill.Length > 0
                && ContainsNormalizedPhrase(normalizedSource, normalizedSkill);
        }

        private bool ContainsNormalizedPhrase(string source, string phrase)
        {
            return (" " + source + " ").Contains(" " + phrase + " ", StringComparison.Ordinal);
        }

        private int CalculateMatchScore(
            List<string> candidateSkills,
            List<string> jobSkills,
            List<string> matchedSkills
        )
        {
            if (candidateSkills.Count == 0 || jobSkills.Count == 0)
            {
                return 0;
            }

            decimal finalScore = (decimal)matchedSkills.Count / jobSkills.Count * 100;

            int roundedScore = Convert.ToInt32(Math.Round(finalScore, 0));

            if (roundedScore > 100)
            {
                roundedScore = 100;
            }

            if (roundedScore < 0)
            {
                roundedScore = 0;
            }

            return roundedScore;
        }

        private static string? MaskBuilderContactJson(string? rawJson)
        {
            if (string.IsNullOrWhiteSpace(rawJson)) return rawJson;
            try
            {
                var node = System.Text.Json.Nodes.JsonNode.Parse(rawJson);
                if (node is System.Text.Json.Nodes.JsonObject obj)
                {
                    var maskedFields = new[] { "email", "phone", "address", "fullName", "website", "linkedin", "github" };
                    foreach (var field in maskedFields)
                    {
                        if (obj.ContainsKey(field)) obj[field] = "[Đã ẩn theo quyền riêng tư]";
                    }
                    if (obj["personalInfo"] is System.Text.Json.Nodes.JsonObject personalInfo)
                    {
                        foreach (var field in maskedFields)
                        {
                            if (personalInfo.ContainsKey(field)) personalInfo[field] = "[Đã ẩn theo quyền riêng tư]";
                        }
                    }
                    return obj.ToJsonString();
                }
            }
            catch
            {
                // Ignore malformed JSON and avoid exposing raw contact fields
                return null;
            }
            return rawJson;
        }
    }
}
