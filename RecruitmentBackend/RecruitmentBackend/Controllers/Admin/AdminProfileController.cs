using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RecruitmentBackend.Data;
using System.Collections.Concurrent;
using System.IO;
using System.Security.Claims;
using System.Text.Json;
using System.Threading.Tasks;

namespace RecruitmentBackend.Controllers
{
    public class UpdateAdminProfileRequest
    {
        public string FullName { get; set; } = string.Empty;
        public string? Phone { get; set; }
        public string? Department { get; set; }
    }

    internal class AdminProfileMeta
    {
        public string FullName { get; set; } = string.Empty;
        public string Phone { get; set; } = string.Empty;
        public string Department { get; set; } = "Quản trị hệ thống";
    }

    [Route("api/[controller]")]
    [ApiController]
    [Authorize(Roles = "Admin")]
    public class AdminProfileController : ControllerBase
    {
        private readonly AppDbContext _context;
        private static readonly string MetaFilePath = Path.Combine(Directory.GetCurrentDirectory(), "admin_profiles.json");
        private static readonly ConcurrentDictionary<string, AdminProfileMeta> Profiles = LoadProfiles();

        public AdminProfileController(AppDbContext context)
        {
            _context = context;
        }

        private static ConcurrentDictionary<string, AdminProfileMeta> LoadProfiles()
        {
            try
            {
                if (System.IO.File.Exists(MetaFilePath))
                {
                    var dict = JsonSerializer.Deserialize<Dictionary<string, AdminProfileMeta>>(System.IO.File.ReadAllText(MetaFilePath));
                    if (dict != null) return new ConcurrentDictionary<string, AdminProfileMeta>(dict);
                }
            }
            catch { }
            return new ConcurrentDictionary<string, AdminProfileMeta>();
        }

        private static void SaveProfiles()
        {
            try
            {
                System.IO.File.WriteAllText(MetaFilePath, JsonSerializer.Serialize(Profiles, new JsonSerializerOptions { WriteIndented = true }));
            }
            catch { }
        }

        [HttpGet]
        public async Task<IActionResult> GetProfile()
        {
            string? accountId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(accountId)) return Unauthorized("Không xác định được tài khoản.");

            var account = await _context.Accounts
                .Include(a => a.RoleEntity)
                .FirstOrDefaultAsync(a => a.AccountID == accountId);
            if (account == null) return NotFound("Tài khoản không tồn tại.");

            Profiles.TryGetValue(accountId, out var meta);
            string defaultName = !string.IsNullOrWhiteSpace(account.Email) && account.Email.Contains('@')
                ? account.Email.Split('@')[0]
                : "Quản trị viên";

            return Ok(new
            {
                accountId = account.AccountID,
                email = account.Email,
                fullName = !string.IsNullOrWhiteSpace(meta?.FullName) ? meta.FullName : defaultName,
                phone = meta?.Phone ?? string.Empty,
                department = !string.IsNullOrWhiteSpace(meta?.Department) ? meta.Department : "Quản trị hệ thống",
                role = account.RoleEntity?.Name ?? "Admin",
                status = account.Status,
                createdAt = account.CreatedAt
            });
        }

        [HttpPut]
        public async Task<IActionResult> UpdateProfile([FromBody] UpdateAdminProfileRequest request)
        {
            string? accountId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(accountId)) return Unauthorized("Không xác định được tài khoản.");
            if (request == null || string.IsNullOrWhiteSpace(request.FullName))
                return BadRequest(new { message = "Vui lòng nhập họ và tên hiển thị." });

            bool exists = await _context.Accounts.AnyAsync(a => a.AccountID == accountId);
            if (!exists) return NotFound(new { message = "Tài khoản không tồn tại." });

            var meta = new AdminProfileMeta
            {
                FullName = request.FullName.Trim(),
                Phone = (request.Phone ?? string.Empty).Trim(),
                Department = string.IsNullOrWhiteSpace(request.Department)
                    ? "Quản trị hệ thống"
                    : request.Department.Trim()
            };

            Profiles[accountId] = meta;
            SaveProfiles();

            return Ok(new
            {
                message = "Cập nhật thông tin tài khoản Admin thành công!",
                fullName = meta.FullName,
                phone = meta.Phone,
                department = meta.Department
            });
        }
    }
}
