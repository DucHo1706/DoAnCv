using System;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace RecruitmentBackend.Utilities
{
    public static class SlugHelper
    {
        private static readonly Regex InvalidCharsRegex = new(@"[^a-z0-9\s-]", RegexOptions.Compiled);
        private static readonly Regex WhitespaceRegex = new(@"[\s-]+", RegexOptions.Compiled);

        /// <summary>
        /// Tạo URL slug thân thiện SEO từ tiêu đề tiếng Việt kèm mã ngắn 6 ký tự (không lộ GUID DB thô).
        /// </summary>
        public static string GenerateJobSlug(string? title, string? seedId = null)
        {
            string normalized = RemoveVietnameseDiacritics((title ?? "viec-lam").Trim().ToLowerInvariant());
            normalized = InvalidCharsRegex.Replace(normalized, " ");
            normalized = WhitespaceRegex.Replace(normalized, "-").Trim('-');

            if (string.IsNullOrWhiteSpace(normalized))
            {
                normalized = "viec-lam";
            }

            if (normalized.Length > 72)
            {
                normalized = normalized.Substring(0, 72).TrimEnd('-');
            }

            string suffix = BuildShortSuffix(seedId);
            return $"{normalized}-{suffix}";
        }

        private static string BuildShortSuffix(string? seedId)
        {
            if (!string.IsNullOrWhiteSpace(seedId))
            {
                byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes($"recruitinsight-slug:{seedId}"));
                return Convert.ToHexString(hash).Substring(0, 6).ToLowerInvariant();
            }

            byte[] randomBytes = RandomNumberGenerator.GetBytes(3);
            return Convert.ToHexString(randomBytes).ToLowerInvariant();
        }

        private static string RemoveVietnameseDiacritics(string text)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;

            text = text.Replace('đ', 'd').Replace('Đ', 'd');
            string formD = text.Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder(formD.Length);
            foreach (char ch in formD)
            {
                UnicodeCategory cat = CharUnicodeInfo.GetUnicodeCategory(ch);
                if (cat != UnicodeCategory.NonSpacingMark)
                {
                    sb.Append(ch);
                }
            }

            return sb.ToString().Normalize(NormalizationForm.FormC);
        }
    }
}
