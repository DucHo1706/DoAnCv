using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using RecruitmentBackend.Data;
using RecruitmentBackend.DTOs.Requests;
using RecruitmentBackend.DTOs.Responses;
using RecruitmentBackend.Interfaces;
using RecruitmentBackend.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Text.Json;
using System.Threading.Tasks;


namespace RecruitmentBackend.Services
{
    public partial class CandidateComparisonService
    {
        private void LogParseIssues(
            AIEvaluation evaluation,
            string applicationId,
            StringListParseResult matchedSkillsResult,
            StringListParseResult missingSkillsResult,
            CriteriaParseResult criteriaResult,
            AnalysisReasonParseResult analysisResult,
            StringListParseResult certificatesResult
        )
        {
            LogParseIssue(
                evaluation,
                applicationId,
                "MatchedSkills",
                matchedSkillsResult.HasParseError,
                matchedSkillsResult.ErrorLineNumber,
                matchedSkillsResult.ErrorBytePosition
            );
            LogParseIssue(
                evaluation,
                applicationId,
                "MissingSkills",
                missingSkillsResult.HasParseError,
                missingSkillsResult.ErrorLineNumber,
                missingSkillsResult.ErrorBytePosition
            );
            LogParseIssue(
                evaluation,
                applicationId,
                "CriteriaResultsJson",
                criteriaResult.HasParseError,
                criteriaResult.ErrorLineNumber,
                criteriaResult.ErrorBytePosition
            );
            LogParseIssue(
                evaluation,
                applicationId,
                "Reason",
                analysisResult.HasParseError,
                analysisResult.ErrorLineNumber,
                analysisResult.ErrorBytePosition
            );
            LogParseIssue(
                evaluation,
                applicationId,
                "Certificates",
                certificatesResult.HasParseError,
                certificatesResult.ErrorLineNumber,
                certificatesResult.ErrorBytePosition
            );
        }

        private void LogParseIssue(
            AIEvaluation evaluation,
            string applicationId,
            string dataPart,
            bool hasParseError,
            long? lineNumber,
            long? bytePosition
        )
        {
            if (hasParseError == false)
            {
                return;
            }

            _logger.LogWarning(
                "Không thể chuẩn hóa đầy đủ {DataPart} của Evaluation {EvaluationId}, Application {ApplicationId}. Line {LineNumber}, Byte {BytePosition}.",
                dataPart,
                evaluation.EvaluationID,
                applicationId,
                lineNumber,
                bytePosition
            );
        }

        private void AddCriterionDefinition(
            List<CandidateCriterionDefinitionDto> criteria,
            string? criterionName,
            int weight,
            int maxScore
        )
        {
            if (string.IsNullOrWhiteSpace(criterionName) == true)
            {
                return;
            }

            bool alreadyExists = criteria.Any(criterion =>
                string.Equals(
                    criterion.CriterionName,
                    criterionName.Trim(),
                    StringComparison.OrdinalIgnoreCase
                )
            );

            if (alreadyExists == true)
            {
                return;
            }

            if (maxScore <= 0)
            {
                maxScore = weight;
            }

            criteria.Add(new CandidateCriterionDefinitionDto
            {
                CriterionName = criterionName.Trim(),
                Weight = weight,
                MaxScore = maxScore
            });
        }

        private void ApplyOverallRanking(List<CandidateComparisonItemDto> candidates)
        {
            foreach (var candidate in candidates)
            {
                candidate.OverallRank = null;
                candidate.SelectedCriterionRank = null;
            }

            var eligibleCandidates = candidates
                .Where(candidate => candidate.AiScore.HasValue)
                .OrderByDescending(candidate => candidate.AiScore)
                .ThenBy(candidate => candidate.CandidateName)
                .ToList();

            decimal? previousScore = null;
            int currentRank = 0;

            for (int index = 0; index < eligibleCandidates.Count; index++)
            {
                var candidate = eligibleCandidates[index];
                if (previousScore.HasValue == false || candidate.AiScore != previousScore)
                {
                    currentRank = index + 1;
                    previousScore = candidate.AiScore;
                }

                candidate.OverallRank = currentRank;
            }

            candidates.Sort((leftCandidate, rightCandidate) =>
            {
                int leftRank = leftCandidate.OverallRank ?? int.MaxValue;
                int rightRank = rightCandidate.OverallRank ?? int.MaxValue;
                int rankComparison = leftRank.CompareTo(rightRank);
                if (rankComparison != 0)
                {
                    return rankComparison;
                }

                return string.Compare(
                    leftCandidate.CandidateName,
                    rightCandidate.CandidateName,
                    StringComparison.OrdinalIgnoreCase
                );
            });
        }

        private void ApplyCriterionRanking(
            List<CandidateComparisonItemDto> candidates,
            string criterionName
        )
        {
            ApplyOverallRanking(candidates);

            var eligibleCandidates = candidates
                .Select(candidate => new
                {
                    Candidate = candidate,
                    Criterion = candidate.CriteriaResults.FirstOrDefault(criterion =>
                        string.Equals(
                            criterion.CriterionName,
                            criterionName,
                            StringComparison.OrdinalIgnoreCase
                        )
                    )
                })
                .Where(item =>
                    item.Criterion != null &&
                    item.Criterion.HasData &&
                    item.Criterion.Score.HasValue &&
                    item.Criterion.MaxScore > 0
                )
                .OrderByDescending(item => GetCriterionPercentage(item.Criterion!))
                .ThenBy(item => item.Candidate.CandidateName)
                .ToList();

            decimal? previousPercentage = null;
            int currentRank = 0;

            for (int index = 0; index < eligibleCandidates.Count; index++)
            {
                var item = eligibleCandidates[index];
                decimal percentage = GetCriterionPercentage(item.Criterion!);

                if (previousPercentage.HasValue == false || percentage != previousPercentage.Value)
                {
                    currentRank = index + 1;
                    previousPercentage = percentage;
                }

                item.Candidate.SelectedCriterionRank = currentRank;
            }

            candidates.Sort((leftCandidate, rightCandidate) =>
            {
                int leftRank = leftCandidate.SelectedCriterionRank ?? int.MaxValue;
                int rightRank = rightCandidate.SelectedCriterionRank ?? int.MaxValue;
                int rankComparison = leftRank.CompareTo(rightRank);
                if (rankComparison != 0)
                {
                    return rankComparison;
                }

                return string.Compare(
                    leftCandidate.CandidateName,
                    rightCandidate.CandidateName,
                    StringComparison.OrdinalIgnoreCase
                );
            });
        }

        private decimal GetCriterionPercentage(CandidateCriterionResultDto criterion)
        {
            if (criterion.Score.HasValue == false || criterion.MaxScore <= 0)
            {
                return 0;
            }

            return decimal.Divide(criterion.Score.Value, criterion.MaxScore);
        }

        private JsonArrayPropertyParseResult ReadStringArrayPropertyWithState(
            JsonElement element,
            string propertyName
        )
        {
            var parseResult = new JsonArrayPropertyParseResult();
            if (TryGetPropertyIgnoreCase(element, propertyName, out var arrayElement) == false)
            {
                return parseResult;
            }

            parseResult.PropertyPresent = true;
            if (arrayElement.ValueKind != JsonValueKind.Array)
            {
                return parseResult;
            }

            parseResult.IsValid = true;
            foreach (var item in arrayElement.EnumerateArray())
            {
                if (item.ValueKind == JsonValueKind.String)
                {
                    string value = item.GetString() ?? string.Empty;
                    if (string.IsNullOrWhiteSpace(value) == true)
                    {
                        parseResult.IsValid = false;
                        continue;
                    }

                    AddUniqueString(parseResult.Values, value);
                }
                else
                {
                    parseResult.IsValid = false;
                }
            }

            return parseResult;
        }

        private string ReadStringProperty(JsonElement element, params string[] propertyNames)
        {
            foreach (var propertyName in propertyNames)
            {
                if (TryGetPropertyIgnoreCase(element, propertyName, out var valueElement) == true &&
                    valueElement.ValueKind == JsonValueKind.String)
                {
                    return valueElement.GetString() ?? string.Empty;
                }
            }

            return string.Empty;
        }

        private NullableIntPropertyParseResult ReadNullableIntPropertyWithState(
            JsonElement element,
            params string[] propertyNames
        )
        {
            var parseResult = new NullableIntPropertyParseResult();

            foreach (var propertyName in propertyNames)
            {
                if (TryGetPropertyIgnoreCase(element, propertyName, out var valueElement) == false)
                {
                    continue;
                }

                parseResult.PropertyPresent = true;

                if (valueElement.ValueKind == JsonValueKind.Null)
                {
                    parseResult.IsValid = true;
                    return parseResult;
                }

                if (valueElement.ValueKind == JsonValueKind.Number && valueElement.TryGetInt32(out int numberValue))
                {
                    parseResult.IsValid = true;
                    parseResult.Value = numberValue;
                    return parseResult;
                }

                if (valueElement.ValueKind == JsonValueKind.String &&
                    int.TryParse(valueElement.GetString(), out int stringValue))
                {
                    parseResult.IsValid = true;
                    parseResult.Value = stringValue;
                    return parseResult;
                }

                return parseResult;
            }

            parseResult.IsValid = true;
            return parseResult;
        }

        private bool TryGetPropertyIgnoreCase(
            JsonElement element,
            string propertyName,
            out JsonElement value
        )
        {
            if (element.ValueKind == JsonValueKind.Object)
            {
                foreach (var property in element.EnumerateObject())
                {
                    if (string.Equals(property.Name, propertyName, StringComparison.OrdinalIgnoreCase) == true)
                    {
                        value = property.Value;
                        return true;
                    }
                }
            }

            value = default;
            return false;
        }

        private void AddUniqueString(List<string> values, string? rawValue)
        {
            if (string.IsNullOrWhiteSpace(rawValue) == true)
            {
                return;
            }

            string value = rawValue.Trim();
            bool alreadyExists = values.Any(existingValue =>
                string.Equals(existingValue, value, StringComparison.OrdinalIgnoreCase)
            );

            if (alreadyExists == false)
            {
                values.Add(value);
            }
        }

    }
}
