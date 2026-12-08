using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using RecruitmentBackend.Authorization;
using RecruitmentBackend.Background;
using RecruitmentBackend.Data;
using RecruitmentBackend.Filters;
using RecruitmentBackend.Interfaces;
using RecruitmentBackend.Services;
using RecruitmentBackend.Settings;
using System;
using System.Net.Http;
using System.Security.Claims;
using System.Text;
using System.Threading.RateLimiting;

namespace Microsoft.Extensions.DependencyInjection
{
    public static class ServiceCollectionExtensions
    {
        public static IServiceCollection AddInfrastructureServices(
            this IServiceCollection services,
            IConfiguration configuration)
        {
            services.Configure<FormOptions>(options =>
            {
                options.MultipartBodyLengthLimit = 10 * 1024 * 1024;
                options.ValueLengthLimit = 1 * 1024 * 1024;
                options.MultipartHeadersLengthLimit = 16384;
            });

            services.AddDbContext<AppDbContext>(options =>
                options.UseSqlServer(configuration.GetConnectionString("DefaultConnection")));

            services.Configure<EmailSettings>(configuration.GetSection("EmailSettings"));

            services.Configure<ForwardedHeadersOptions>(options =>
            {
                options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
                options.KnownNetworks.Clear();
                options.KnownProxies.Clear();
            });

            services.AddSignalR();
            services.AddHealthChecks();
            services.AddExceptionHandler<GlobalExceptionHandler>();
            services.AddProblemDetails();

            services.AddControllers(options =>
            {
                options.Filters.Add<InputSanitizerFilter>();
            });

            services.AddEndpointsApiExplorer();
            services.AddSwaggerGen(options =>
            {
                options.SwaggerDoc("v1", new OpenApiInfo { Title = "Recruitment Backend API", Version = "v1" });
                options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
                {
                    Name = "Authorization",
                    Type = SecuritySchemeType.Http,
                    Scheme = "Bearer",
                    BearerFormat = "JWT",
                    In = ParameterLocation.Header,
                    Description = "Nhập token JWT theo dạng: Bearer {token}"
                });
                options.AddSecurityRequirement(new OpenApiSecurityRequirement
                {
                    {
                        new OpenApiSecurityScheme
                        {
                            Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" }
                        },
                        Array.Empty<string>()
                    }
                });
            });

            return services;
        }

        public static IServiceCollection AddAuthAndSecurity(
            this IServiceCollection services,
            IConfiguration configuration)
        {
            var configuredOrigins = configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? Array.Empty<string>();
            var allowedOrigins = new[]
            {
                "http://localhost:3000",
                "http://localhost:5173",
                "https://recruitinsightai.com",
                "https://www.recruitinsightai.com"
            }
            .Concat(configuredOrigins.Where(o => !string.IsNullOrWhiteSpace(o)).Select(o => o.Trim().TrimEnd('/')))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

            services.AddCors(options =>
            {
                options.AddPolicy("AllowReactApp", policy =>
                    policy.WithOrigins(allowedOrigins)
                          .AllowAnyHeader()
                          .AllowAnyMethod()
                          .AllowCredentials());
            });

            services.AddAuthorizationBuilder()
                .AddPolicy("ApplicationAccess", policy =>
                    policy.Requirements.Add(new ApplicationAccessRequirement()))
                .AddPolicy("JobAccess", policy =>
                    policy.Requirements.Add(new JobAccessRequirement()));
            services.AddScoped<IAuthorizationHandler, ApplicationAccessHandler>();
            services.AddScoped<IAuthorizationHandler, JobAccessHandler>();

            services.AddRateLimiter(options =>
            {
                options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
                options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(httpContext =>
                {
                    string? accountId = httpContext.User.FindFirstValue(ClaimTypes.NameIdentifier);
                    string clientIp = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown_ip";
                    string partitionKey = string.IsNullOrWhiteSpace(accountId) ? $"ip:{clientIp}" : $"account:{accountId}";
                    return RateLimitPartition.GetFixedWindowLimiter(
                        partitionKey: partitionKey,
                        factory: _ => new FixedWindowRateLimiterOptions
                        {
                            AutoReplenishment = true,
                            PermitLimit = 100,
                            QueueLimit = 0,
                            Window = TimeSpan.FromMinutes(1)
                        });
                });

                // Chính sách chống spam riêng cho Chatbot AI:
                // - Khách chưa đăng nhập (theo IP): burst 6 lượt, hồi 1 lượt/3 phút (~20 lượt/giờ)
                // - Tài khoản đã đăng nhập: 12 lượt/phút
                options.AddPolicy("AiChatPolicy", httpContext =>
                {
                    string? accountId = httpContext.User.FindFirstValue(ClaimTypes.NameIdentifier);
                    if (string.IsNullOrWhiteSpace(accountId))
                    {
                        string clientIp = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown_ip";
                        return RateLimitPartition.GetTokenBucketLimiter(
                            partitionKey: $"aichat:guest:{clientIp}",
                            factory: _ => new TokenBucketRateLimiterOptions
                            {
                                AutoReplenishment = true,
                                TokenLimit = 6,
                                TokensPerPeriod = 1,
                                ReplenishmentPeriod = TimeSpan.FromMinutes(3),
                                QueueLimit = 0
                            });
                    }

                    return RateLimitPartition.GetSlidingWindowLimiter(
                        partitionKey: $"aichat:user:{accountId}",
                        factory: _ => new SlidingWindowRateLimiterOptions
                        {
                            AutoReplenishment = true,
                            PermitLimit = 12,
                            Window = TimeSpan.FromMinutes(1),
                            SegmentsPerWindow = 2,
                            QueueLimit = 0
                        });
                });

                // Chính sách chống spam riêng cho Phân tích CV bằng AI:
                // Burst 5 lượt, hồi 1 lượt/4 phút (~15 lượt/giờ) cho mỗi tài khoản
                options.AddPolicy("AiCvAnalysisPolicy", httpContext =>
                {
                    string? accountId = httpContext.User.FindFirstValue(ClaimTypes.NameIdentifier);
                    string clientIp = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown_ip";
                    string partitionKey = string.IsNullOrWhiteSpace(accountId)
                        ? $"aicv:ip:{clientIp}"
                        : $"aicv:user:{accountId}";

                    return RateLimitPartition.GetTokenBucketLimiter(
                        partitionKey: partitionKey,
                        factory: _ => new TokenBucketRateLimiterOptions
                        {
                            AutoReplenishment = true,
                            TokenLimit = 5,
                            TokensPerPeriod = 1,
                            ReplenishmentPeriod = TimeSpan.FromMinutes(4),
                            QueueLimit = 0
                        });
                });

                // Chính sách chống brute-force / spam tài khoản cho Auth: 10 lượt/phút mỗi IP
                options.AddPolicy("AuthStrictPolicy", httpContext =>
                {
                    string clientIp = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown_ip";
                    return RateLimitPartition.GetSlidingWindowLimiter(
                        partitionKey: $"auth:ip:{clientIp}",
                        factory: _ => new SlidingWindowRateLimiterOptions
                        {
                            AutoReplenishment = true,
                            PermitLimit = 10,
                            Window = TimeSpan.FromMinutes(1),
                            SegmentsPerWindow = 2,
                            QueueLimit = 0
                        });
                });

                options.OnRejected = async (context, token) =>
                {
                    context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
                    context.HttpContext.Response.ContentType = "application/json";

                    if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                    {
                        context.HttpContext.Response.Headers["Retry-After"] =
                            ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString();
                    }

                    string path = context.HttpContext.Request.Path.Value?.ToLowerInvariant() ?? string.Empty;
                    bool isGuest = string.IsNullOrWhiteSpace(
                        context.HttpContext.User.FindFirstValue(ClaimTypes.NameIdentifier));

                    string message = path.StartsWith("/api/chatbot")
                        ? (isGuest
                            ? "Bạn đã dùng hết lượt hỏi nhanh dành cho khách. Vui lòng chờ vài phút hoặc đăng nhập tài khoản Ứng viên để có nhiều lượt hỏi hơn."
                            : "Bạn đang gửi câu hỏi hơi nhanh. Vui lòng chờ giây lát rồi thử lại nhé.")
                        : path.StartsWith("/api/cv-preview")
                            ? "Bạn đã đạt giới hạn lượt phân tích CV bằng AI trong khoảng thời gian này. Vui lòng thử lại sau vài phút."
                            : (path.StartsWith("/api/auth") || path.StartsWith("/api/users/register"))
                                ? "Bạn thao tác quá nhiều lần trong 1 phút. Vui lòng chờ 1 phút rồi thử lại."
                                : "Hệ thống ghi nhận quá nhiều yêu cầu từ thiết bị của bạn. Vui lòng thử lại sau 1 phút.";

                    await context.HttpContext.Response.WriteAsJsonAsync(new
                    {
                        status = 429,
                        message
                    }, token);
                };
            });

            var jwtSettings = configuration.GetSection("Jwt");
            var jwtKey = jwtSettings["Key"];
            if (string.IsNullOrWhiteSpace(jwtKey))
            {
                throw new InvalidOperationException("Thiếu cấu hình Jwt:Key trong môi trường chạy.");
            }

            var key = Encoding.ASCII.GetBytes(jwtKey);
            services.AddAuthentication(options =>
            {
                options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
                options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
            })
            .AddJwtBearer(options =>
            {
                options.RequireHttpsMetadata = false;
                options.SaveToken = true;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new SymmetricSecurityKey(key),
                    ValidateIssuer = true,
                    ValidIssuer = jwtSettings["Issuer"],
                    ValidateAudience = true,
                    ValidAudience = jwtSettings["Audience"],
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.Zero
                };
                options.Events = new JwtBearerEvents
                {
                    OnMessageReceived = context =>
                    {
                        string? accessToken = context.Request.Query["access_token"];
                        PathString path = context.HttpContext.Request.Path;
                        if (!string.IsNullOrWhiteSpace(accessToken) &&
                            (path.StartsWithSegments("/hubs/notifications") || path.StartsWithSegments("/hubs/ai-evaluation")))
                        {
                            context.Token = accessToken;
                        }
                        return Task.CompletedTask;
                    }
                };
            });

            return services;
        }

        public static IServiceCollection AddAiAndHttpClients(
            this IServiceCollection services,
            IConfiguration configuration)
        {
            string pythonAiBaseUrl = configuration["PythonAiApiUrl"] ?? "http://127.0.0.1:8000";
            if (!pythonAiBaseUrl.EndsWith("/")) pythonAiBaseUrl += "/";
            string? aiInternalApiKey = configuration["AiInternalApiKey"];

            void ConfigurePythonAiClient(HttpClient client, TimeSpan timeout)
            {
                client.BaseAddress = new Uri(pythonAiBaseUrl);
                client.Timeout = timeout;
                if (!string.IsNullOrWhiteSpace(aiInternalApiKey))
                {
                    client.DefaultRequestHeaders.Remove("X-Internal-Api-Key");
                    client.DefaultRequestHeaders.Add("X-Internal-Api-Key", aiInternalApiKey.Trim());
                }
            }

            services.AddHttpClient("FileDownload", client =>
            {
                client.Timeout = TimeSpan.FromSeconds(30);
                client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "RecruitInsightAI/1.0");
            });

            services.AddHttpClient("PythonAiProxy", client => ConfigurePythonAiClient(client, TimeSpan.FromMinutes(3)));
            services.AddHttpClient<IAiService, AiService>(client => ConfigurePythonAiClient(client, TimeSpan.FromMinutes(5)));
            services.AddHttpClient<ChatbotService>(client => ConfigurePythonAiClient(client, TimeSpan.FromMinutes(2)));
            services.AddHttpClient<CandidateEmailAiService>(client => ConfigurePythonAiClient(client, TimeSpan.FromMinutes(2)));

            return services;
        }

        public static IServiceCollection AddApplicationServices(this IServiceCollection services)
        {
            services.AddMemoryCache();

            // Boundary interfaces
            services.AddScoped<IFileService, FileService>();
            services.AddScoped<IEmailSenderService, EmailSenderService>();
            services.AddScoped<IMetadataChangeNotifier, MetadataChangeNotifier>();

            // Background queues & schedulers
            services.AddSingleton<IAiEvaluationQueue, AiEvaluationQueue>();
            services.AddHostedService<AiEvaluationWorker>();
            services.AddHostedService<MiningSchedulerService>();

            // Core & Auth
            services.AddScoped<AuthService>();
            services.AddScoped<NotificationService>();
            services.AddScoped<AuditLogService>();

            // Candidate
            services.AddScoped<ProfileService>();

            // Recruiter
            services.AddScoped<JobService>();
            services.AddScoped<ApplicationService>();
            services.AddScoped<InterviewService>();
            services.AddScoped<TalentPoolService>();
            services.AddScoped<CandidateComparisonService>();

            // Admin & Catalog
            services.AddScoped<UserService>();
            services.AddScoped<DashboardService>();
            services.AddScoped<BranchService>();
            services.AddScoped<CategoryService>();
            services.AddScoped<JobLevelService>();
            services.AddScoped<JobPositionService>();

            // AI & Mining
            services.AddScoped<AiEvaluationService>();
            services.AddScoped<AprioriService>();
            services.AddScoped<HighUtilityService>();
            services.AddScoped<CandidateCvDomainService>();
            services.AddScoped<SkillDiscoveryService>();

            return services;
        }
    }
}
