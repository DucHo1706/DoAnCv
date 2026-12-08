using Microsoft.EntityFrameworkCore;
using RecruitmentBackend.Data;
using RecruitmentBackend.Interfaces;
using RecruitmentBackend.Models;
using RecruitmentBackend.Constants;
using System.Text.Json;


namespace RecruitmentBackend.Services
{
    public partial class DashboardService
    {
        private static DateTime? GetMinAppliedAtByTimeRange(string? timeRange)
        {
            if (string.IsNullOrWhiteSpace(timeRange) == true)
            {
                return null;
            }

            DateTime now = VietnamTimeService.NowLocal;

            if (timeRange == "today")
            {
                return now.Date;
            }

            if (timeRange == "week")
            {
                return now.AddDays(-7);
            }

            if (timeRange == "month")
            {
                return now.AddMonths(-1);
            }

            if (timeRange == "quarter")
            {
                return now.AddMonths(-3);
            }

            if (timeRange == "year")
            {
                return now.AddYears(-1);
            }

            return null;
        }

        private static List<object> BuildSkillCloudData(IEnumerable<DashboardApplicationItem> dashboardApplications)
        {
            var skillList = new List<string>();

            foreach (var item in dashboardApplications)
            {
                string? matchedSkillsJson = null;
                string? cvSkillsJson = null;

                matchedSkillsJson = item.MatchedSkills;
                cvSkillsJson = item.CvExtractedSkills;

                var matchedSkills = ParseStringListFromJson(matchedSkillsJson);
                var cvSkills = ParseStringListFromJson(cvSkillsJson);

                if (matchedSkills.Count > 0)
                {
                    skillList.AddRange(matchedSkills);
                }
                else
                {
                    skillList.AddRange(cvSkills);
                }
            }

            return skillList
                .Where(skill => string.IsNullOrWhiteSpace(skill) == false)
                .Select(skill => skill.Trim())
                .GroupBy(skill => skill, StringComparer.OrdinalIgnoreCase)
                .Select(group => new
                {
                    text = group.Key,
                    value = group.Count()
                })
                .OrderByDescending(item => item.value)
                .Take(30)
                .Cast<object>()
                .ToList();
        }

        private static List<object> BuildFitScoreDistribution(IEnumerable<DashboardApplicationItem> evaluatedApplications)
        {
            var scoreList = evaluatedApplications
                .Where(item => item.FitScore.HasValue)
                .Select(item => item.FitScore!.Value)
                .ToList();

            var distribution = new List<object>
            {
                new { range = "Dưới 50", count = scoreList.Count(score => score < 50) },
                new { range = "50-70", count = scoreList.Count(score => score >= 50 && score < 70) },
                new { range = "70-85", count = scoreList.Count(score => score >= 70 && score < 85) },
                new { range = "Trên 85", count = scoreList.Count(score => score >= 85) }
            };

            return distribution;
        }

        private static List<object> BuildTopCandidates(IEnumerable<DashboardApplicationItem> evaluatedApplications)
        {
            return evaluatedApplications
                .Where(item => item.FitScore.HasValue)
                .OrderByDescending(item => item.FitScore!.Value)
                .Take(5)
                .Select(item =>
                {
                    string featuredSkill = "Chưa bóc tách";

                    var matchedSkills = ParseStringListFromJson(item.MatchedSkills);

                    if (matchedSkills.Count > 0)
                    {
                        featuredSkill = matchedSkills.First();
                    }
                    else
                    {
                        var cvSkills = ParseStringListFromJson(item.CvExtractedSkills);

                        if (cvSkills.Count > 0)
                        {
                            featuredSkill = cvSkills.First();
                        }
                    }

                    string email = "Chưa cập nhật";

                    if (string.IsNullOrWhiteSpace(item.Email) == false)
                    {
                        email = item.Email!;
                    }

                    string candidateName = "Ứng viên chưa cập nhật tên";

                    if (string.IsNullOrWhiteSpace(item.CandidateName) == false)
                    {
                        candidateName = item.CandidateName;
                    }

                    string jobTitle = "Chưa cập nhật";

                    if (string.IsNullOrWhiteSpace(item.PositionName) == false)
                    {
                        jobTitle = item.PositionName;
                    }

                    string classification = "Chưa phân loại";

                    if (string.IsNullOrWhiteSpace(item.Classification) == false)
                    {
                        classification = item.Classification;
                    }

                    return new
                    {
                        applicationId = item.ApplicationId,
                        candidateId = item.CandidateId,
                        candidateName,
                        email,
                        jobId = item.JobId,
                        jobTitle,
                        featuredSkill,
                        fitScore = item.FitScore!.Value,
                        aiScore = item.FitScore!.Value,
                        classification
                    };
                })
                .Cast<object>()
                .ToList();
        }

        private static List<object> BuildDegreeData(IEnumerable<DashboardApplicationItem> dashboardApplications)
        {
            return dashboardApplications
                .Where(item => string.IsNullOrWhiteSpace(item.Degree) == false)
                .GroupBy(item => item.Degree)
                .Select(group => new
                {
                    type = group.Key,
                    value = group.Count()
                })
                .OrderByDescending(item => item.value)
                .Cast<object>()
                .ToList();
        }

        private static List<object> BuildUniversityData(IEnumerable<DashboardApplicationItem> dashboardApplications)
        {
            return dashboardApplications
                .Where(item => string.IsNullOrWhiteSpace(item.University) == false)
                .GroupBy(item => item.University)
                .Select(group => new
                {
                    type = group.Key,
                    value = group.Count()
                })
                .OrderByDescending(item => item.value)
                .Take(5)
                .Cast<object>()
                .ToList();
        }

        private static List<object> BuildExperienceData(IEnumerable<DashboardApplicationItem> dashboardApplications)
        {
            var experienceList = dashboardApplications
                .Select(item => item.YearsOfExperience)
                .ToList();

            var experienceData = new List<object>
            {
                new { range = "Dưới 1 năm", count = experienceList.Count(years => (years ?? 0) < 1) },
                new { range = "1-3 năm", count = experienceList.Count(years => (years ?? 0) >= 1 && (years ?? 0) <= 3) },
                new { range = "3-5 năm", count = experienceList.Count(years => (years ?? 0) > 3 && (years ?? 0) <= 5) },
                new { range = "Trên 5 năm", count = experienceList.Count(years => (years ?? 0) > 5) }
            };

            return experienceData;
        }

        private static List<string> ParseStringListFromJson(string? json)
        {
            var result = new List<string>();

            if (string.IsNullOrWhiteSpace(json) == true)
            {
                return result;
            }

            if (json.Trim() == "[]")
            {
                return result;
            }

            try
            {
                var parsedList = JsonSerializer.Deserialize<List<string>>(json);

                if (parsedList != null)
                {
                    foreach (var item in parsedList)
                    {
                        if (string.IsNullOrWhiteSpace(item) == false)
                        {
                            result.Add(item.Trim());
                        }
                    }
                }
            }
            catch
            {
                var fallbackItems = json
                    .Replace("[", "")
                    .Replace("]", "")
                    .Replace("\"", "")
                    .Split(',', StringSplitOptions.RemoveEmptyEntries);

                foreach (var fallbackItem in fallbackItems)
                {
                    if (string.IsNullOrWhiteSpace(fallbackItem) == false)
                    {
                        result.Add(fallbackItem.Trim());
                    }
                }
            }

            return result;
        }
    }
}
