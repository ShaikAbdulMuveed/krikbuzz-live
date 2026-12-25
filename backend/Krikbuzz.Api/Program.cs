using Krikbuzz.Api.Data;
using Krikbuzz.Api.Models;
using Krikbuzz.Api.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using System.Text;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("Krikbuzz");
if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException(
        "Configure the PostgreSQL connection using ConnectionStrings:Krikbuzz.");
}

connectionString = PostgresConnectionStringNormalizer.Normalize(connectionString);

var jwtSecret = builder.Configuration["Jwt:Secret"];
if (string.IsNullOrWhiteSpace(jwtSecret) || Encoding.UTF8.GetByteCount(jwtSecret) < 32)
{
    throw new InvalidOperationException("Configure Jwt:Secret with at least 32 bytes.");
}

var jwtIssuer = builder.Configuration["Jwt:Issuer"] ?? "KrikbuzzLive";
var jwtAudience = builder.Configuration["Jwt:Audience"] ?? "KrikbuzzLiveFans";

builder.Services.AddControllers();
builder.Services.AddOpenApi();
builder.Services.AddDbContext<MatchDbContext>(options => options.UseNpgsql(connectionString));
builder.Services.AddSingleton<BallFanout>();
builder.Services.AddSingleton<JwtTokenService>();
builder.Services.AddScoped<IPasswordHasher<AppUser>, PasswordHasher<AppUser>>();
builder.Services.AddSingleton<DemoMatchSimulator>();
builder.Services.AddHostedService(provider => provider.GetRequiredService<DemoMatchSimulator>());
builder.Services.AddHostedService<CinematicDemoMatchSimulator>();
builder.Services.AddHttpClient<IAiChatCompletionClient, OpenAiCompatibleChatCompletionClient>(
    client => client.Timeout = TimeSpan.FromSeconds(8));
builder.Services.AddHttpClient<IEmailSender, BrevoEmailSender>(
    client => client.Timeout = TimeSpan.FromSeconds(10));
var voiceProvider = builder.Configuration["Voice:Provider"] ?? "groq";
builder.Services.AddHttpClient<GroqAudioTranscriber>(
    client => client.Timeout = TimeSpan.FromSeconds(20));
builder.Services.AddHttpClient<CloudflareAudioTranscriber>(
    client => client.Timeout = TimeSpan.FromSeconds(20));
builder.Services.AddHttpClient<GeminiAudioTranscriber>(
    client => client.Timeout = TimeSpan.FromSeconds(20));
if (voiceProvider.Equals("gemini", StringComparison.OrdinalIgnoreCase))
{
    builder.Services.AddScoped<IAudioTranscriber>(provider =>
        provider.GetRequiredService<GeminiAudioTranscriber>());
}
else if (voiceProvider.Equals("cloudflare", StringComparison.OrdinalIgnoreCase))
{
    builder.Services.AddScoped<IAudioTranscriber>(provider =>
        provider.GetRequiredService<CloudflareAudioTranscriber>());
}
else
{
    builder.Services.AddScoped<IAudioTranscriber>(provider =>
        provider.GetRequiredService<GroqAudioTranscriber>());
}
builder.Services.AddScoped<EmailOtpService>();
builder.Services.AddScoped<ChatModerator>();
builder.Services.AddScoped<AskMatchService>();
builder.Services.AddScoped<AiCommentaryGenerator>();
builder.Services.AddScoped<FanEngagementService>();
builder.Services.AddScoped<InningsSummaryService>();
builder.Services.AddHostedService<BallCommentaryWorker>();
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("chat", context =>
    {
        var partitionKey = context.User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? context.Connection.RemoteIpAddress?.ToString()
            ?? "anonymous";
        return RateLimitPartition.GetSlidingWindowLimiter(partitionKey, _ =>
            new SlidingWindowRateLimiterOptions
            {
                AutoReplenishment = true,
                PermitLimit = 5,
                Window = TimeSpan.FromSeconds(10),
                SegmentsPerWindow = 5,
                QueueLimit = 0,
                QueueProcessingOrder = QueueProcessingOrder.OldestFirst
            });
    });
    options.AddPolicy("auth", context =>
    {
        var partitionKey = context.Connection.RemoteIpAddress?.ToString() ?? "anonymous";
        return RateLimitPartition.GetFixedWindowLimiter(partitionKey, _ =>
            new FixedWindowRateLimiterOptions
            {
                AutoReplenishment = true,
                PermitLimit = 10,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            });
    });
});
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtIssuer,
            ValidateAudience = true,
            ValidAudience = jwtAudience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSecret)),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(30),
            RoleClaimType = System.Security.Claims.ClaimTypes.Role,
            NameClaimType = System.Security.Claims.ClaimTypes.Name
        };
    });
builder.Services.AddAuthorization();
builder.Services.AddCors(options =>
{
    var frontendOrigin = builder.Configuration["Frontend:Origin"] ?? "http://localhost:5173";
    options.AddPolicy("Frontend", policy =>
        policy.WithOrigins(frontendOrigin).AllowAnyHeader().AllowAnyMethod());
});

var app = builder.Build();
var frontendIndexPath = app.Environment.WebRootPath is { } webRootPath
    ? Path.Combine(webRootPath, "index.html")
    : null;
var servesFrontend = frontendIndexPath is not null && File.Exists(frontendIndexPath);

await using (var scope = app.Services.CreateAsyncScope())
{
    var db = scope.ServiceProvider.GetRequiredService<MatchDbContext>();
    await db.Database.MigrateAsync();
    if (!await db.Matches.AnyAsync(match => match.Id == DemoMatchSimulator.MatchId))
    {
        db.Matches.Add(new Match
        {
            Id = DemoMatchSimulator.MatchId,
            HomeTeam = "India",
            AwayTeam = "Australia",
            Status = "live",
            CreatedAtUtc = DateTimeOffset.UtcNow
        });
        await db.SaveChangesAsync();
    }
    if (!await db.Matches.AnyAsync(match => match.Id == CinematicDemoMatchSimulator.MatchId))
    {
        db.Matches.Add(new Match
        {
            Id = CinematicDemoMatchSimulator.MatchId,
            HomeTeam = "India",
            AwayTeam = "Australia",
            Status = "live",
            CreatedAtUtc = DateTimeOffset.UtcNow
        });
        await db.SaveChangesAsync();
    }

    var adminEmail = builder.Configuration["BootstrapAdmin:Email"];
    var adminPassword = builder.Configuration["BootstrapAdmin:Password"];
    if (string.IsNullOrWhiteSpace(adminEmail) != string.IsNullOrWhiteSpace(adminPassword))
    {
        throw new InvalidOperationException(
            "Configure both BootstrapAdmin:Email and BootstrapAdmin:Password to provision an admin.");
    }

    if (!string.IsNullOrWhiteSpace(adminEmail))
    {
        var normalizedEmail = adminEmail.Trim().ToUpperInvariant();
        var admin = await db.Users.SingleOrDefaultAsync(
            user => user.NormalizedEmail == normalizedEmail);

        if (admin is null)
        {
            admin = new AppUser
            {
                Email = adminEmail.Trim(),
                NormalizedEmail = normalizedEmail,
                Name = "Match Administrator",
                NormalizedName = "MATCH ADMINISTRATOR",
                Role = UserRoles.Admin,
                EmailVerified = true,
                CreatedAtUtc = DateTimeOffset.UtcNow
            };
            var passwordHasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<AppUser>>();
            admin.PasswordHash = passwordHasher.HashPassword(admin, adminPassword!);
            db.Users.Add(admin);
            await db.SaveChangesAsync();
        }
        else if (admin.Role != UserRoles.Admin)
        {
            throw new InvalidOperationException(
                "The configured bootstrap admin email already belongs to a non-admin user.");
        }
        else if (!admin.EmailVerified)
        {
            admin.EmailVerified = true;
            await db.SaveChangesAsync();
        }
    }
}

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

if (servesFrontend)
{
    app.UseDefaultFiles();
    app.UseStaticFiles();
}

app.UseRouting();
app.UseCors("Frontend");
app.UseWebSockets();
app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();
app.MapControllers();

if (servesFrontend)
{
    app.MapFallback(async context =>
    {
        var path = context.Request.Path;
        if (path.StartsWithSegments("/api")
            || path.StartsWithSegments("/ws")
            || Path.HasExtension(path.Value))
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }

        context.Response.ContentType = "text/html";
        await context.Response.SendFileAsync(frontendIndexPath!);
    });
}

app.Run();

public partial class Program
{
}
