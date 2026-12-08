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
        private ParsedCandidateData ParseCandidate(
            RawCandidateData rawCandidate,
            string jobId,
            string jobTitle
        )
        {
            string candidateEmail = rawCandidate.AccountEmail;
            if (string.IsNullOrWhiteSpace(rawCandidate.CvEmail) == false)
            {
                candidateEmail = rawCandidate.CvEmail.Trim();
            }

            string candidatePhone = rawCandidate.CandidatePhone;
            if (string.IsNullOrWhiteSpace(rawCandidate.CvPhone) == false)
            {
                candidatePhone = rawCandidate.CvPhone.Trim();
            }

            var candidate = new CandidateComparisonItemDto
            {
                ApplicationId = rawCandidate.ApplicationId,
                CandidateId = rawCandidate.CandidateId,
                CandidateName = rawCandidate.CandidateName ?? string.Empty,
                CandidateEmail = candidateEmail ?? string.Empty,
                CandidatePhone = candidatePhone ?? string.Empty,
                JobId = jobId,
                JobTitle = jobTitle,
                ApplicationStatus = rawCandidate.ApplicationStatus ?? string.Empty,
                AppliedAt = rawCandidate.AppliedAt,
                CvUrl = rawCandidate.CvUrl ?? string.Empty,
                Degree = rawCandidate.Degree ?? string.Empty,
                Major = rawCandidate.Major ?? string.Empty,
                University = rawCandidate.University ?? string.Empty,
                YearsOfExperience = rawCandidate.YearsOfExperience
            };

            var certificatesParseResult = ParseStringList(rawCandidate.CertificatesJson);
            candidate.Certificates = certificatesParseResult.Values;

            if (rawCandidate.Evaluation == null)
            {
                candidate.AiDataStatus = "missing";
                candidate.AiDataMessage = "Hồ sơ chưa có đánh giá AI.";
                candidate.Classification = "Chưa phân loại";
                candidate.Summary = "Chưa có đánh giá AI.";
                return new ParsedCandidateData(candidate, new List<CandidateCriterionResultDto>());
            }

            var evaluation = rawCandidate.Evaluation;
            candidate.AiScore = evaluation.FitScore;
            candidate.Classification = evaluation.Classification ?? "Chưa phân loại";

            var matchedSkillsParseResult = ParseStringList(evaluation.MatchedSkills);
            var missingSkillsParseResult = ParseStringList(evaluation.MissingSkills);
            var criteriaParseResult = ParseCriteriaResults(evaluation.CriteriaResultsJson);
            var analysisParseResult = ParseAnalysisReason(evaluation.Reason, candidate);

            candidate.MatchedSkills = matchedSkillsParseResult.Values;
            candidate.MissingSkills = missingSkillsParseResult.Values;

            LogParseIssues(
                evaluation,
                rawCandidate.ApplicationId,
                matchedSkillsParseResult,
                missingSkillsParseResult,
                criteriaParseResult,
                analysisParseResult,
                certificatesParseResult
            );

            bool isAiError = string.Equals(
                evaluation.Classification,
                "AI_ERROR",
                StringComparison.OrdinalIgnoreCase
            );

            if (isAiError == true)
            {
                candidate.AiDataStatus = "error";
                candidate.AiDataMessage = "AI chưa thể hoàn tất đánh giá hồ sơ này.";
                candidate.AiScore = null;
            }
            else
            {
                bool hasParseError =
                    matchedSkillsParseResult.HasParseError ||
                    missingSkillsParseResult.HasParseError ||
                    criteriaParseResult.HasParseError ||
                    analysisParseResult.HasParseError;

                bool hasUsableComparisonData =
                    candidate.AiScore.HasValue ||
                    matchedSkillsParseResult.HasRecognizedStructure ||
                    missingSkillsParseResult.HasRecognizedStructure ||
                    criteriaParseResult.HasRecognizedStructure ||
                    analysisParseResult.HasUsableStructuredData;

                bool allRequiredFieldsAreComplete =
                    matchedSkillsParseResult.IsComplete &&
                    missingSkillsParseResult.IsComplete &&
                    criteriaParseResult.IsComplete &&
                    analysisParseResult.IsComplete;

                if (hasParseError == true && hasUsableComparisonData == false)
                {
                    candidate.AiDataStatus = "invalid";
                    candidate.AiDataMessage = "Dữ liệu phân tích AI không hợp lệ và không thể chuẩn hóa an toàn.";
                }
                else if (allRequiredFieldsAreComplete == false)
                {
                    candidate.AiDataStatus = "partial";
                    candidate.AiDataMessage = "Hồ sơ có đánh giá AI nhưng thiếu hoặc không đọc được một phần dữ liệu phân tích chi tiết.";
                }
                else
                {
                    candidate.AiDataStatus = "ready";
                    candidate.AiDataMessage = "Dữ liệu đánh giá AI đã sẵn sàng.";
                }

                if (certificatesParseResult.HasParseError == true && candidate.AiDataStatus == "ready")
                {
                    candidate.AiDataStatus = "partial";
                    candidate.AiDataMessage = "Dữ liệu đánh giá AI đã sẵn sàng nhưng thông tin chứng chỉ bị thiếu hoặc không đúng định dạng.";
                }
            }

            return new ParsedCandidateData(candidate, criteriaParseResult.Values);
        }

        private AnalysisReasonParseResult ParseAnalysisReason(
            string? reason,
            CandidateComparisonItemDto candidate
        )
        {
            var parseResult = new AnalysisReasonParseResult();
            candidate.Summary = reason ?? string.Empty;

            if (string.IsNullOrWhiteSpace(reason) == true)
            {
                return parseResult;
            }

            parseResult.SourcePresent = true;
            string originalText = reason.Trim();
            string jsonText = originalText;
            int firstBraceIndex = jsonText.IndexOf('{');

            if (firstBraceIndex > 0)
            {
                jsonText = jsonText.Substring(firstBraceIndex);
            }

            if (jsonText.StartsWith("{") == false)
            {
                parseResult.IsPlainText = true;

                if (originalText.StartsWith("\"") == true)
                {
                    try
                    {
                        using var stringDocument = JsonDocument.Parse(originalText);
                        if (stringDocument.RootElement.ValueKind == JsonValueKind.String)
                        {
                            candidate.Summary = stringDocument.RootElement.GetString() ?? string.Empty;
                            parseResult.IsJsonString = true;
                        }
                    }
                    catch (JsonException)
                    {
                        // Plain text is a supported legacy value. It is not split into structured fields.
                    }
                }

                return parseResult;
            }

            try
            {
                using var document = JsonDocument.Parse(jsonText);
                if (document.RootElement.ValueKind != JsonValueKind.Object)
                {
                    parseResult.HasInvalidFields = true;
                    return parseResult;
                }

                JsonElement analysisElement = document.RootElement;
                bool hasNestedScoreAnalysis = TryGetPropertyIgnoreCase(
                    document.RootElement,
                    "score_analysis",
                    out var scoreAnalysisElement
                );

                if (hasNestedScoreAnalysis == true)
                {
                    if (scoreAnalysisElement.ValueKind != JsonValueKind.Object)
                    {
                        parseResult.HasInvalidFields = true;
                        return parseResult;
                    }

                    analysisElement = scoreAnalysisElement;
                }

                var strengthsResult = ReadStringArrayPropertyWithState(
                    analysisElement,
                    "strengths"
                );
                var weaknessesResult = ReadStringArrayPropertyWithState(
                    analysisElement,
                    "weaknesses"
                );

                candidate.Strengths = strengthsResult.Values;
                candidate.Weaknesses = weaknessesResult.Values;

                parseResult.StrengthsPresent = strengthsResult.PropertyPresent;
                parseResult.StrengthsValid = strengthsResult.IsValid;
                parseResult.WeaknessesPresent = weaknessesResult.PropertyPresent;
                parseResult.WeaknessesValid = weaknessesResult.IsValid;

                bool summaryPresent = TryGetPropertyIgnoreCase(
                    analysisElement,
                    "summary",
                    out var summaryElement
                );
                parseResult.SummaryPresent = summaryPresent;

                if (summaryPresent == true)
                {
                    if (summaryElement.ValueKind == JsonValueKind.String)
                    {
                        candidate.Summary = summaryElement.GetString() ?? string.Empty;
                        parseResult.SummaryValid = true;
                    }
                    else
                    {
                        parseResult.SummaryValid = false;
                    }
                }

                parseResult.JsonShapeRecognized =
                    hasNestedScoreAnalysis ||
                    strengthsResult.PropertyPresent ||
                    weaknessesResult.PropertyPresent ||
                    summaryPresent;

                if (parseResult.JsonShapeRecognized == false ||
                    (strengthsResult.PropertyPresent && strengthsResult.IsValid == false) ||
                    (weaknessesResult.PropertyPresent && weaknessesResult.IsValid == false) ||
                    (summaryPresent == true && parseResult.SummaryValid == false))
                {
                    parseResult.HasInvalidFields = true;
                }
            }
            catch (JsonException exception)
            {
                candidate.Strengths = new List<string>();
                candidate.Weaknesses = new List<string>();
                parseResult.HasMalformedJson = true;
                parseResult.ErrorLineNumber = exception.LineNumber;
                parseResult.ErrorBytePosition = exception.BytePositionInLine;
            }

            return parseResult;
        }

        private CriteriaParseResult ParseCriteriaResults(string? jsonText)
        {
            var parseResult = new CriteriaParseResult();

            if (string.IsNullOrWhiteSpace(jsonText) == true)
            {
                return parseResult;
            }

            parseResult.SourcePresent = true;

            try
            {
                using var document = JsonDocument.Parse(jsonText);
                if (document.RootElement.ValueKind != JsonValueKind.Array)
                {
                    parseResult.HasInvalidRoot = true;
                    return parseResult;
                }

                parseResult.JsonArrayRecognized = true;

                foreach (var item in document.RootElement.EnumerateArray())
                {
                    if (item.ValueKind != JsonValueKind.Object)
                    {
                        parseResult.HasInvalidItems = true;
                        continue;
                    }

                    string criterionName = ReadStringProperty(item, "criterionName", "criterion_name");
                    if (string.IsNullOrWhiteSpace(criterionName) == true)
                    {
                        parseResult.HasInvalidItems = true;
                        continue;
                    }

                    var weightResult = ReadNullableIntPropertyWithState(item, "weight");
                    var maxScoreResult = ReadNullableIntPropertyWithState(
                        item,
                        "maxScore",
                        "max_score"
                    );
                    var scoreResult = ReadNullableIntPropertyWithState(item, "score");

                    int weight = weightResult.Value ?? 0;
                    int maxScore = maxScoreResult.Value ?? 0;
                    int? score = scoreResult.Value;

                    if (weightResult.PropertyPresent == false ||
                        weightResult.IsValid == false ||
                        weightResult.Value.HasValue == false ||
                        maxScoreResult.PropertyPresent == false || maxScoreResult.IsValid == false ||
                        maxScore <= 0 ||
                        scoreResult.IsValid == false)
                    {
                        parseResult.HasInvalidItems = true;
                    }

                    string comment = string.Empty;
                    bool commentPresent = TryGetPropertyIgnoreCase(item, "comment", out var commentElement);
                    if (commentPresent == true)
                    {
                        if (commentElement.ValueKind == JsonValueKind.String)
                        {
                            comment = commentElement.GetString() ?? string.Empty;
                        }
                        else
                        {
                            parseResult.HasInvalidItems = true;
                        }
                    }

                    parseResult.Values.Add(new CandidateCriterionResultDto
                    {
                        CriterionName = criterionName.Trim(),
                        Weight = weight,
                        MaxScore = maxScore,
                        Score = score,
                        Comment = comment,
                        HasData = score.HasValue
                    });
                }
            }
            catch (JsonException exception)
            {
                parseResult.HasMalformedJson = true;
                parseResult.ErrorLineNumber = exception.LineNumber;
                parseResult.ErrorBytePosition = exception.BytePositionInLine;
            }

            return parseResult;
        }

        private StringListParseResult ParseStringList(string? sourceText)
        {
            var parseResult = new StringListParseResult();

            if (string.IsNullOrWhiteSpace(sourceText) == true)
            {
                return parseResult;
            }

            parseResult.SourcePresent = true;

            try
            {
                using var document = JsonDocument.Parse(sourceText);
                if (document.RootElement.ValueKind != JsonValueKind.Array)
                {
                    parseResult.HasInvalidRoot = true;
                    return parseResult;
                }

                parseResult.JsonArrayRecognized = true;

                foreach (var item in document.RootElement.EnumerateArray())
                {
                    string value = string.Empty;

                    if (item.ValueKind == JsonValueKind.String)
                    {
                        value = item.GetString() ?? string.Empty;
                    }
                    else if (item.ValueKind == JsonValueKind.Object)
                    {
                        value = ReadStringProperty(item, "name", "skillName", "skill");
                    }
                    else
                    {
                        parseResult.HasInvalidItems = true;
                    }

                    if (string.IsNullOrWhiteSpace(value) == true && item.ValueKind != JsonValueKind.String)
                    {
                        parseResult.HasInvalidItems = true;
                    }

                    AddUniqueString(parseResult.Values, value);
                }
            }
            catch (JsonException exception)
            {
                parseResult.HasMalformedJson = true;
                parseResult.ErrorLineNumber = exception.LineNumber;
                parseResult.ErrorBytePosition = exception.BytePositionInLine;
            }

            return parseResult;
        }

    }
}
