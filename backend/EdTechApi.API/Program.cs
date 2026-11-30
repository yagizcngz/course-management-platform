using EdTechApi.Business.Interfaces;
using EdTechApi.Business.Services;
using EdTechApi.DataAccess.Context;
using Microsoft.EntityFrameworkCore;
using FluentValidation;
using FluentValidation.AspNetCore;
using EdTechApi.Business.ValidationRules;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using System.Text;

using EdTechApi.Business.BackgroundJobs;

var builder = WebApplication.CreateBuilder(args);

// 1. Add Database Context and tell it where the migrations live
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(
        builder.Configuration.GetConnectionString("DefaultConnection"),
        b => b.MigrationsAssembly("EdTechApi.DataAccess")
    ));

// Add MemoryCache for OTP storage
builder.Services.AddMemoryCache();

// Service registrations
builder.Services.AddScoped<IEmailService, EmailService>();

// 2. Add Dependency Injection for our Business Services
builder.Services.AddScoped<IStudentService, StudentService>();
builder.Services.AddScoped<ICourseService, CourseService>();
builder.Services.AddScoped<IEnrollmentService, EnrollmentService>();
builder.Services.AddScoped<ITeacherService, TeacherService>();
builder.Services.AddScoped<IAnnouncementService, AnnouncementService>();
builder.Services.AddScoped<IWalletService, WalletService>();
builder.Services.AddScoped<ICategoryService, CategoryService>();
builder.Services.AddScoped<IVerificationCodeService, VerificationCodeService>();
builder.Services.AddScoped<IAccountService, AccountService>();
builder.Services.AddScoped<ITeacherApplicationService, TeacherApplicationService>();
builder.Services.AddScoped<IProfileStatsService, ProfileStatsService>();
builder.Services.AddScoped<IReportService, ReportService>();
builder.Services.AddSingleton<EdTechApi.API.Services.TokenService>();
// Cleans up deleted records whose retention period has expired once a day
builder.Services.AddHostedService<SoftDeleteCleanupService>();
builder.Services.AddFluentValidationAutoValidation();
builder.Services.AddValidatorsFromAssemblyContaining<UpdateStudentRequestValidator>();

// Add standard API services
// One error shape for every failure: ProblemDetails (RFC 7807), with the user-facing message in "detail"
builder.Services.AddProblemDetails();
builder.Services.AddControllers(options => options.Filters.Add<EdTechApi.API.Middlewares.ProblemDetailsResultFilter>()).AddJsonOptions(options =>
{
    options.JsonSerializerOptions.ReferenceHandler = System.Text.Json.Serialization.ReferenceHandler.IgnoreCycles;
});

// All origins open in development; production only allows Cors:AllowedOrigins (comma-separated, e.g. https://ekurs.example)
var allowedOrigins = (builder.Configuration["Cors:AllowedOrigins"] ?? "")
    .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowWebClient", policy =>
    {
        if (builder.Environment.IsDevelopment()) policy.AllowAnyOrigin();
        else policy.WithOrigins(allowedOrigins);
        policy.AllowAnyMethod().AllowAnyHeader().WithExposedHeaders(EdTechApi.API.Helpers.PagedResult.TotalCountHeader);
    });
});

// HMAC-SHA256 key must be at least 32 bytes; short keys can be cracked offline, anyone can generate tokens with a sample key
var jwtKey = builder.Configuration["Jwt:Key"] ?? "";
if (Encoding.UTF8.GetByteCount(jwtKey) < 32)
    throw new InvalidOperationException("Jwt:Key en az 32 bayt olmalı (appsettings.json veya ortam değişkeni Jwt__Key).");
if (jwtKey.StartsWith("YOUR_SECRET") && !builder.Environment.IsDevelopment())
    throw new InvalidOperationException("Jwt:Key hâlâ appsettings.example.json'daki örnek değer; canlıda gizli, rastgele bir anahtar verin.");

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = builder.Configuration["Jwt:Issuer"],
            ValidAudience = builder.Configuration["Jwt:Audience"],
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey))
        };
        // User is looked up by immutable Id in token; even with an unexpired token, requests from a closed account
        // are rejected. Role must also match database: demoted admin/instructor cannot keep that role with an old token for the rest of its lifetime.
        options.Events = new JwtBearerEvents
        {
            OnTokenValidated = async ctx =>
            {
                var db = ctx.HttpContext.RequestServices.GetRequiredService<AppDbContext>();
                if (!await EdTechApi.API.Helpers.ClaimsPrincipalExtensions.AttachCurrentUserAsync(ctx.Principal!, db))
                    ctx.Fail("Geçersiz token veya kapatılmış hesap.");
            }
        };
    });
builder.Services.AddOpenApi();

// Login/register endpoints: 10 requests per minute per IP
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("auth", http => System.Threading.RateLimiting.RateLimitPartition.GetFixedWindowLimiter(
        http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new System.Threading.RateLimiting.FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1) }));
    // Community write endpoints (forum, likes, friendship, messages): 30 requests per minute per user, blocks spam
    options.AddPolicy("community", http => System.Threading.RateLimiting.RateLimitPartition.GetFixedWindowLimiter(
        EdTechApi.API.Helpers.ClaimsPrincipalExtensions.GetUserId(http.User)?.ToString() ?? http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new System.Threading.RateLimiting.FixedWindowRateLimiterOptions { PermitLimit = 30, Window = TimeSpan.FromMinutes(1) }));
    // File upload (profile picture, course image, video): 20 files per 10 minutes per user; slows down filling the disk
    options.AddPolicy("uploads", http => System.Threading.RateLimiting.RateLimitPartition.GetFixedWindowLimiter(
        EdTechApi.API.Helpers.ClaimsPrincipalExtensions.GetUserId(http.User)?.ToString() ?? http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new System.Threading.RateLimiting.FixedWindowRateLimiterOptions { PermitLimit = 20, Window = TimeSpan.FromMinutes(10) }));
    // Public help form: 5 requests per hour per IP, prevents filling the table and overflowing email notifications
    options.AddPolicy("support", http => System.Threading.RateLimiting.RateLimitPartition.GetFixedWindowLimiter(
        http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new System.Threading.RateLimiting.FixedWindowRateLimiterOptions { PermitLimit = 5, Window = TimeSpan.FromHours(1) }));
});

var app = builder.Build();

if (jwtKey.StartsWith("YOUR_SECRET"))
    app.Logger.LogWarning("Jwt:Key hâlâ appsettings.example.json'daki örnek değer; herkes token üretebilir. appsettings.json'da değiştirin.");

using (var scope = app.Services.CreateScope())
{
    try
    {
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        // in development, schema updates automatically for everyone who clones; in production, migration is applied deliberately
        if (app.Environment.IsDevelopment()) db.Database.Migrate();
        EdTechApi.API.Helpers.DataSeeder.Run(db, builder.Configuration, app.Environment.IsDevelopment());
    }
    catch (Exception ex)
    {
        app.Logger.LogWarning(ex, "Seed atlandı (veritabanı hazır değil mi?)");
    }
}

// `dotnet run -- --seed-only`: writes schema and seed data then exits (database/seed-demo.sql is generated this way)
if (args.Contains("--seed-only")) return;

app.UseCors("AllowWebClient");
// error middleware at the very beginning: static file, authentication, and rate limit errors also return without leaking details
app.UseMiddleware<EdTechApi.API.Middlewares.ExceptionMiddleware>();
// empty error responses (401 challenge, 403, 404 route, 429 rate limit) get a ProblemDetails body too
app.UseStatusCodePages();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}
else
{
    app.UseHsts();
}

// API serves only JSON and uploaded files: browser does not sniff content type, response is closed to frames and scripts
app.Use(async (ctx, next) =>
{
    var h = ctx.Response.Headers;
    h.XContentTypeOptions = "nosniff";
    h.XFrameOptions = "DENY";
    h["Referrer-Policy"] = "no-referrer";
    h.ContentSecurityPolicy = "default-src 'none'; frame-ancestors 'none'";
    await next();
});

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();
app.MapControllers();

app.Run();