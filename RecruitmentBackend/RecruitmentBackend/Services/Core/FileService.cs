using CloudinaryDotNet;
using CloudinaryDotNet.Actions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using RecruitmentBackend.Interfaces;
using System;
using System.IO;
using System.Threading.Tasks;

namespace RecruitmentBackend.Services
{
    public class FileService : IFileService
    {
        private readonly Cloudinary? _cloudinary;
        private readonly string _localUploadsRoot;

        public FileService(IConfiguration config)
        {
            _localUploadsRoot = Path.Combine(Directory.GetCurrentDirectory(), "Uploads");

            string? cloudName = config["Cloudinary:CloudName"];
            string? apiKey = config["Cloudinary:ApiKey"];
            string? apiSecret = config["Cloudinary:ApiSecret"];

            if (!string.IsNullOrWhiteSpace(cloudName)
                && !string.IsNullOrWhiteSpace(apiKey)
                && !string.IsNullOrWhiteSpace(apiSecret))
            {
                var account = new Account(cloudName.Trim(), apiKey.Trim(), apiSecret.Trim());
                _cloudinary = new Cloudinary(account);
            }
        }

        public async Task<string> SaveFileAsync(IFormFile file)
        {
            if (file == null || file.Length == 0)
            {
                return null;
            }

            string fileExtension = Path.GetExtension(file.FileName).ToLower();
            string fileNameWithoutExtension = Path.GetFileNameWithoutExtension(file.FileName);
            string publicId = $"{Guid.NewGuid()}_{fileNameWithoutExtension}";

            if (_cloudinary == null)
            {
                Directory.CreateDirectory(_localUploadsRoot);
                string safeName = $"{Guid.NewGuid()}{fileExtension}";
                string fullPath = Path.Combine(_localUploadsRoot, safeName);
                using (var fs = new FileStream(fullPath, FileMode.Create))
                {
                    await file.CopyToAsync(fs);
                }
                return $"/Uploads/{safeName}";
            }

            using var stream = file.OpenReadStream();

            if (fileExtension == ".png" || fileExtension == ".jpg" || fileExtension == ".jpeg")
            {
                var imageUploadParams = new ImageUploadParams()
                {
                    File = new FileDescription(file.FileName, stream),
                    Folder = "cv_uploads",
                    PublicId = publicId,
                    Type = "upload"
                };

                var imageUploadResult = await _cloudinary.UploadAsync(imageUploadParams);

                if (imageUploadResult.Error != null)
                {
                    throw new Exception($"Lỗi upload Cloudinary: {imageUploadResult.Error.Message}");
                }

                return imageUploadResult.SecureUrl?.ToString();
            }

            var rawUploadParams = new RawUploadParams()
            {
                File = new FileDescription(file.FileName, stream),
                Folder = "cv_uploads",
                PublicId = publicId,
                Type = "upload"
            };

            var rawUploadResult = await _cloudinary.UploadAsync(rawUploadParams);

            if (rawUploadResult.Error != null)
            {
                throw new Exception($"Lỗi upload Cloudinary: {rawUploadResult.Error.Message}");
            }

            return rawUploadResult.SecureUrl?.ToString();
        }

        public async Task<bool> DeleteFileAsync(string publicId)
        {
            if (_cloudinary == null || string.IsNullOrWhiteSpace(publicId))
            {
                return false;
            }

            var deletionParams = new DeletionParams(publicId)
            {
                ResourceType = ResourceType.Raw
            };

            var result = await _cloudinary.DestroyAsync(deletionParams);

            return result.Result == "ok";
        }
    }
}