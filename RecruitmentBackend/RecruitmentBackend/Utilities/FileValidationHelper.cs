using Microsoft.AspNetCore.Http;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;

namespace RecruitmentBackend.Utilities
{
    public static class FileValidationHelper
    {
        private const long MaxAvatarBytes = 5 * 1024 * 1024;
        private const long MaxCvBytes = 10 * 1024 * 1024;

        private static readonly HashSet<string> AllowedImageExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ".png", ".jpg", ".jpeg", ".webp"
        };

        private static readonly HashSet<string> AllowedCvExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ".pdf", ".docx", ".png", ".jpg", ".jpeg", ".webp"
        };

        public static async Task<(bool IsValid, string Message)> ValidateImageFileAsync(IFormFile? file)
        {
            if (file == null || file.Length == 0)
                return (false, "Vui lòng chọn tệp ảnh hợp lệ.");

            if (file.Length > MaxAvatarBytes)
                return (false, "Ảnh đại diện vượt quá dung lượng tối đa 5 MB.");

            var ext = Path.GetExtension(file.FileName ?? string.Empty).ToLowerInvariant();
            if (!AllowedImageExtensions.Contains(ext))
                return (false, "Chỉ hỗ trợ ảnh định dạng PNG, JPG, JPEG hoặc WEBP.");

            var header = await ReadHeaderBytesAsync(file, 12);
            if (!MatchesSignature(ext, header))
                return (false, "Nội dung tệp ảnh không hợp lệ hoặc đã bị hỏng.");

            return (true, string.Empty);
        }

        public static async Task<(bool IsValid, string Message)> ValidateCvFileAsync(IFormFile? file)
        {
            if (file == null || file.Length == 0)
                return (false, "Tệp đính kèm đang trống.");

            if (file.Length > MaxCvBytes)
                return (false, "Tệp đính kèm vượt quá dung lượng tối đa 10 MB.");

            var ext = Path.GetExtension(file.FileName ?? string.Empty).ToLowerInvariant();
            if (!AllowedCvExtensions.Contains(ext))
                return (false, "Chỉ hỗ trợ tệp định dạng PDF, DOCX, PNG, JPG hoặc WEBP.");

            var header = await ReadHeaderBytesAsync(file, 12);
            if (!MatchesSignature(ext, header))
                return (false, "Nội dung tệp không đúng với định dạng được khai báo.");

            return (true, string.Empty);
        }

        private static async Task<byte[]> ReadHeaderBytesAsync(IFormFile file, int count)
        {
            var buffer = new byte[count];
            await using var stream = file.OpenReadStream();
            var read = await stream.ReadAsync(buffer.AsMemory(0, count));
            return read == count ? buffer : buffer[..read];
        }

        private static bool MatchesSignature(string ext, byte[] header)
        {
            return ext switch
            {
                ".pdf" => header.Length >= 5 && header[0] == 0x25 && header[1] == 0x50 && header[2] == 0x44 && header[3] == 0x46 && header[4] == 0x2D,
                ".docx" => header.Length >= 2 && header[0] == 0x50 && header[1] == 0x4B,
                ".png" => header.Length >= 8 && header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47,
                ".jpg" or ".jpeg" => header.Length >= 3 && header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF,
                ".webp" => header.Length >= 12 && header[0] == 0x52 && header[1] == 0x49 && header[2] == 0x46 && header[3] == 0x46
                           && header[8] == 0x57 && header[9] == 0x45 && header[10] == 0x42 && header[11] == 0x50,
                _ => false
            };
        }
    }
}
