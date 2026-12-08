using Microsoft.EntityFrameworkCore;
using RecruitmentBackend.Data;
using RecruitmentBackend.Hubs;
using RecruitmentBackend.Models;
using RecruitmentBackend.Services;
using System.IO;
using System.Linq;

var builder = WebApplication.CreateBuilder(args);

builder.WebHost.ConfigureKestrel(options =>
{
    options.Limits.MaxRequestBodySize = 10 * 1024 * 1024;
});

builder.Services
    .AddInfrastructureServices(builder.Configuration)
    .AddAuthAndSecurity(builder.Configuration)
    .AddAiAndHttpClients(builder.Configuration)
    .AddApplicationServices();

var app = builder.Build();

app.UseExceptionHandler();
app.UseForwardedHeaders();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

// Xác thực phải chạy trước Rate Limiter để limiter có thể chia quota theo AccountID.
app.UseCors("AllowReactApp");
app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();

app.MapControllers();
app.MapHealthChecks("/health");
app.MapHub<AIEvaluationHub>("/hubs/ai-evaluation");
app.MapHub<NotificationHub>("/hubs/notifications");

var uploadPath = Path.Combine(builder.Environment.ContentRootPath, "Uploads");
if (!Directory.Exists(uploadPath))
{
    Directory.CreateDirectory(uploadPath);
}

using (var scope = app.Services.CreateScope())
{
    var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await context.Database.MigrateAsync();

    var passwordHasher = new Microsoft.AspNetCore.Identity.PasswordHasher<Account>();
    var legacyAccounts = await context.Accounts
        .Where(a => a.PasswordHash != null && !a.PasswordHash.StartsWith("AQAAAA"))
        .ToListAsync();

    if (legacyAccounts.Count > 0)
    {
        foreach (var acc in legacyAccounts)
        {
            acc.PasswordHash = passwordHasher.HashPassword(acc, acc.PasswordHash!);
        }
        await context.SaveChangesAsync();
    }
}

app.Run();
