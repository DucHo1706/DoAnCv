using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RecruitmentBackend.Controllers;
using RecruitmentBackend.Data;
using RecruitmentBackend.DTOs.Responses;
using RecruitmentBackend.Interfaces;
using RecruitmentBackend.Utilities;
using RecruitmentBackend.Models;
using RecruitmentBackend.Constants;
using RecruitmentBackend.DTOs.Requests;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Claims;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Threading.Tasks;
using System.Net.Http;
using Microsoft.AspNetCore.SignalR;
using RecruitmentBackend.Background;
using RecruitmentBackend.Hubs;

namespace RecruitmentBackend.Services
{
    public partial class ApplicationService
    {
        private static bool HasCompleteDetailedAnalysis(string? reason)
        {
            if (string.IsNullOrWhiteSpace(reason)) return false;
            try
            {
                using var document = JsonDocument.Parse(reason);
                var root = document.RootElement;
                return root.ValueKind == JsonValueKind.Object
                    && root.TryGetProperty("analysis_version", out var analysisVersion)
                    && analysisVersion.ValueKind == JsonValueKind.Number
                    && analysisVersion.TryGetInt32(out var version)
                    && version >= 4
                    && root.TryGetProperty("score_analysis", out var scoreAnalysis)
                    && scoreAnalysis.ValueKind == JsonValueKind.Object
                    && root.TryGetProperty("criteria_results", out var criteriaResults)
                    && criteriaResults.ValueKind == JsonValueKind.Array
                    && root.TryGetProperty("optimization_tips", out var optimizationTips)
                    && optimizationTips.ValueKind == JsonValueKind.Array
                    && optimizationTips.GetArrayLength() > 0
                    && root.TryGetProperty("language_review", out var languageReview)
                    && languageReview.ValueKind == JsonValueKind.Object
                    && (!languageReview.TryGetProperty("insufficient_data", out var insufficientData)
                        || insufficientData.ValueKind != JsonValueKind.True)
                    && (!languageReview.TryGetProperty("is_fallback", out var languageFallback)
                        || languageFallback.ValueKind != JsonValueKind.True)
                    && root.TryGetProperty("mock_interview", out var studyPlan)
                    && studyPlan.ValueKind == JsonValueKind.Array
                    && studyPlan.GetArrayLength() > 0;
            }
            catch (JsonException)
            {
                return false;
            }
        }

        private static readonly HashSet<string> AllowedCvExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ".pdf", ".docx", ".png", ".jpg", ".jpeg", ".webp"
        };

        private static string? ValidateCvFile(byte[] bytes, string fileName)
        {
            if (bytes.Length == 0) return "Tệp CV đang trống.";
            if (bytes.Length > 10 * 1024 * 1024) return "Tệp CV vượt quá dung lượng tối đa 10 MB.";
            var extension = Path.GetExtension(fileName);
            if (!AllowedCvExtensions.Contains(extension))
                return "Định dạng tệp không được hỗ trợ. Vui lòng dùng PDF, DOCX, PNG, JPG hoặc WEBP.";

            bool signatureMatches = extension.ToLowerInvariant() switch
            {
                ".pdf" => bytes.Length >= 5 && bytes.AsSpan(0, 5).SequenceEqual("%PDF-"u8),
                ".docx" => bytes.Length >= 2 && bytes[0] == (byte)'P' && bytes[1] == (byte)'K',
                ".png" => bytes.Length >= 8 && bytes.AsSpan(0, 8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }),
                ".jpg" or ".jpeg" => bytes.Length >= 3 && bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF,
                ".webp" => bytes.Length >= 12 && bytes.AsSpan(0, 4).SequenceEqual("RIFF"u8) && bytes.AsSpan(8, 4).SequenceEqual("WEBP"u8),
                _ => false
            };
            return signatureMatches ? null : "Nội dung tệp không đúng với định dạng được khai báo hoặc tệp đã bị hỏng.";
        }

        private static string BuildCvBuilderText(string contentJson)
        {
            using var document = JsonDocument.Parse(contentJson);
            var output = new StringBuilder();
            AppendBuilderValue(document.RootElement, output, null);
            return output.ToString().Trim();
        }

        private static void AppendBuilderValue(JsonElement element, StringBuilder output, string? label)
        {
            if (element.ValueKind == JsonValueKind.Object)
            {
                foreach (var property in element.EnumerateObject())
                {
                    // Dữ liệu trình bày của CV Builder không phải nội dung nghề nghiệp và
                    // tuyệt đối không được đưa chuỗi base64/icon vào pipeline chấm điểm AI.
                    if (property.Name.Equals("avatarDataUrl", StringComparison.OrdinalIgnoreCase)
                        || property.Name.Equals("imageDataUrl", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }
                    AppendBuilderValue(property.Value, output, property.Name);
                }
                return;
            }

            if (element.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in element.EnumerateArray())
                {
                    AppendBuilderValue(item, output, label);
                }
                return;
            }

            if (element.ValueKind != JsonValueKind.String) return;
            var value = element.GetString()?.Trim();
            if (string.IsNullOrWhiteSpace(value)) return;
            output.AppendLine(string.IsNullOrWhiteSpace(label) ? value : $"{label}: {value}");
        }


        private static string NormalizeClassification(string? classification)
        {
            if (string.IsNullOrWhiteSpace(classification))
            {
                return "Chưa phân loại";
            }

            return classification.Trim().ToLowerInvariant() switch
            {
                "phu hop" => "Phù hợp",
                "phù hợp" => "Phù hợp",
                "nen xem xet" => "Nên xem xét",
                "nên xem xét" => "Nên xem xét",
                "chua phu hop" => "Chưa phù hợp",
                "chưa phù hợp" => "Chưa phù hợp",
                _ => classification.Trim()
            };
        }

        private static void AddSkillsFromJson(List<string> targetSkills, string sourceText)
        {
            if (string.IsNullOrWhiteSpace(sourceText) == true)
            {
                return;
            }

            try
            {
                var skillsList = JsonSerializer.Deserialize<List<string>>(sourceText);

                if (skillsList != null)
                {
                    foreach (var skill in skillsList)
                    {
                        var cleanedSkill = skill.Trim();

                        if (cleanedSkill.Length == 0)
                        {
                            continue;
                        }

                        bool existed = targetSkills.Any(existingSkill =>
                            string.Equals(
                                existingSkill.Trim(),
                                cleanedSkill,
                                StringComparison.OrdinalIgnoreCase
                            )
                        );

                        if (!existed)
                        {
                            targetSkills.Add(cleanedSkill);
                        }
                    }

                    return;
                }
            }
            catch
            {
            }

            var separators = new char[] { ',', ';', '\n', '\r', '|', '/', '\\' };
            var rawSkills = sourceText.Split(separators, StringSplitOptions.RemoveEmptyEntries);

            foreach (var rawSkill in rawSkills)
            {
                var cleanedSkill = rawSkill.Trim();

                if (cleanedSkill.Length == 0)
                {
                    continue;
                }

                bool existed = targetSkills.Any(existingSkill =>
                    string.Equals(
                        existingSkill.Trim(),
                        cleanedSkill,
                        StringComparison.OrdinalIgnoreCase
                    )
                );

                if (!existed)
                {
                    targetSkills.Add(cleanedSkill);
                }
            }
        }
    }
}
