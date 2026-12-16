using unplayd.Caching;
using unplayd.Companies;
using unplayd.Games;
using unplayd.Reviews;
using unplayd.Users;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.FileProviders;
using Npgsql;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

builder.Services.AddControllers();
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

// IGDB cache: queue + one-request-per-second worker. Secrets come from the
// environment: IGDB_CLIENT_ID, IGDB_CLIENT_SECRET, ConnectionStrings__Default.
builder.Services.AddSingleton<CacheQueue>();
builder.Services.AddHttpClient<IgdbClient>();
builder.Services.AddSingleton<NpgsqlDataSource>(sp =>
    NpgsqlDataSource.Create(
        sp.GetRequiredService<IConfiguration>().GetConnectionString("Default")
        ?? throw new InvalidOperationException("ConnectionStrings__Default is not set.")));
builder.Services.AddSingleton<CacheRepository>();
builder.Services.AddSingleton<UserRepository>();
builder.Services.AddSingleton<ReviewRepository>();
builder.Services.AddSingleton<GameRepository>();
builder.Services.AddSingleton<CompanyRepository>();

// Uploaded profile pictures live on disk under Uploads:Path (default "uploads"
// in the project folder) and are served from /uploads.
var uploadsRoot = Path.GetFullPath(builder.Configuration["Uploads:Path"] ?? "uploads", builder.Environment.ContentRootPath);
builder.Services.AddSingleton(new IconStorage(uploadsRoot));
builder.Services.AddHostedService<CacheWorker>();

// Session cookie. The cookie holds the signed-in user, encrypted and signed by
// ASP.NET Data Protection. An API must answer 401/403, not redirect to a login page.
builder.Services
    .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.Cookie.Name = "unplayd_session";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
        options.ExpireTimeSpan = TimeSpan.FromHours(6);
        options.SlidingExpiration = true;
        options.Events.OnRedirectToLogin = ctx => { ctx.Response.StatusCode = StatusCodes.Status401Unauthorized; return Task.CompletedTask; };
        options.Events.OnRedirectToAccessDenied = ctx => { ctx.Response.StatusCode = StatusCodes.Status403Forbidden; return Task.CompletedTask; };
    });

// Rate limits per client IP, for the endpoints that can be abused (password
// guessing, account spam). Names are used by [EnableRateLimiting] on actions.
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = async (context, ct) =>
    {
        if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
            context.HttpContext.Response.Headers.RetryAfter = ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString();
        await context.HttpContext.Response.WriteAsync("Too many requests. Try again later.", ct);
    };

    options.AddPolicy(RateLimits.Login, http => PerIp(http, permits: 5, window: TimeSpan.FromMinutes(1)));
    options.AddPolicy(RateLimits.IconUpload, http => PerIp(http, permits: 10, window: TimeSpan.FromMinutes(1)));
    options.AddPolicy(RateLimits.Register, http => PerIp(http, permits: 5, window: TimeSpan.FromMinutes(1)));

    static RateLimitPartition<string> PerIp(HttpContext http, int permits, TimeSpan window) =>
        RateLimitPartition.GetFixedWindowLimiter(
            http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = permits,
                Window = window,
                QueueLimit = 0, // reject at once, do not queue
            });
});

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new PhysicalFileProvider(uploadsRoot),
    RequestPath = "/uploads",
    // Files are only ever images; stop browsers from guessing another type.
    OnPrepareResponse = ctx => ctx.Context.Response.Headers.XContentTypeOptions = "nosniff",
});

app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();

/// <summary>Names of the rate limit policies.</summary>
public static class RateLimits
{
    public const string Login = "login";
    public const string Register = "register";
    public const string IconUpload = "icon-upload";
}
