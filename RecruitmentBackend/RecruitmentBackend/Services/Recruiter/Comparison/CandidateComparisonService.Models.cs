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
        private class StringListParseResult
        {
            public List<string> Values { get; set; } = new List<string>();
            public bool SourcePresent { get; set; }
            public bool JsonArrayRecognized { get; set; }
            public bool HasInvalidRoot { get; set; }
            public bool HasInvalidItems { get; set; }
            public bool HasMalformedJson { get; set; }
            public long? ErrorLineNumber { get; set; }
            public long? ErrorBytePosition { get; set; }

            public bool HasParseError =>
                HasInvalidRoot || HasInvalidItems || HasMalformedJson;

            public bool HasRecognizedStructure =>
                JsonArrayRecognized && (HasInvalidItems == false || Values.Count > 0);

            public bool IsComplete =>
                SourcePresent && JsonArrayRecognized && HasParseError == false;
        }

        private class CriteriaParseResult
        {
            public List<CandidateCriterionResultDto> Values { get; } = new List<CandidateCriterionResultDto>();
            public bool SourcePresent { get; set; }
            public bool JsonArrayRecognized { get; set; }
            public bool HasInvalidRoot { get; set; }
            public bool HasInvalidItems { get; set; }
            public bool HasMalformedJson { get; set; }
            public long? ErrorLineNumber { get; set; }
            public long? ErrorBytePosition { get; set; }

            public bool HasParseError =>
                HasInvalidRoot || HasInvalidItems || HasMalformedJson;

            public bool HasRecognizedStructure =>
                JsonArrayRecognized && (HasInvalidItems == false || Values.Count > 0);

            public bool IsComplete =>
                SourcePresent && JsonArrayRecognized && HasParseError == false;
        }

        private class AnalysisReasonParseResult
        {
            public bool SourcePresent { get; set; }
            public bool IsPlainText { get; set; }
            public bool IsJsonString { get; set; }
            public bool JsonShapeRecognized { get; set; }
            public bool StrengthsPresent { get; set; }
            public bool StrengthsValid { get; set; }
            public bool WeaknessesPresent { get; set; }
            public bool WeaknessesValid { get; set; }
            public bool SummaryPresent { get; set; }
            public bool SummaryValid { get; set; }
            public bool HasInvalidFields { get; set; }
            public bool HasMalformedJson { get; set; }
            public long? ErrorLineNumber { get; set; }
            public long? ErrorBytePosition { get; set; }

            public bool HasParseError => HasInvalidFields || HasMalformedJson;

            public bool HasUsableStructuredData =>
                (StrengthsPresent && StrengthsValid) ||
                (WeaknessesPresent && WeaknessesValid);

            public bool IsComplete =>
                SourcePresent &&
                JsonShapeRecognized &&
                StrengthsPresent &&
                StrengthsValid &&
                WeaknessesPresent &&
                WeaknessesValid &&
                SummaryPresent &&
                SummaryValid &&
                HasParseError == false;
        }

        private class JsonArrayPropertyParseResult
        {
            public List<string> Values { get; } = new List<string>();
            public bool PropertyPresent { get; set; }
            public bool IsValid { get; set; }
        }

        private class NullableIntPropertyParseResult
        {
            public bool PropertyPresent { get; set; }
            public bool IsValid { get; set; }
            public int? Value { get; set; }
        }

        private class RawCandidateData
        {
            public string ApplicationId { get; set; } = string.Empty;
            public string CandidateId { get; set; } = string.Empty;
            public string CandidateName { get; set; } = string.Empty;
            public string AccountEmail { get; set; } = string.Empty;
            public string CandidatePhone { get; set; } = string.Empty;
            public string ApplicationStatus { get; set; } = string.Empty;
            public DateTime AppliedAt { get; set; }
            public string CvUrl { get; set; } = string.Empty;
            public string? CvEmail { get; set; }
            public string? CvPhone { get; set; }
            public string? Degree { get; set; }
            public string? Major { get; set; }
            public string? University { get; set; }
            public double? YearsOfExperience { get; set; }
            public string? CertificatesJson { get; set; }
            public AIEvaluation? Evaluation { get; set; }
        }

        private class ParsedCandidateData
        {
            public CandidateComparisonItemDto Candidate { get; }
            public List<CandidateCriterionResultDto> ParsedCriteria { get; }

            public ParsedCandidateData(
                CandidateComparisonItemDto candidate,
                List<CandidateCriterionResultDto> parsedCriteria
            )
            {
                Candidate = candidate;
                ParsedCriteria = parsedCriteria;
            }
        }
    }
}
