using DentalClinic.Web.Data;
using DentalClinic.Web.Models;
using DentalClinic.Web.Models.Enums;
using DentalClinic.Web.Services;
using DentalClinic.Web.Services.Calendar;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using System.Threading.RateLimiting;

var builder = WebApplication.CreateBuilder(args);

builder.WebHost.ConfigureKestrel(options =>
    options.Limits.MaxRequestBodySize = 5 * 1024 * 1024);

builder.Services.Configure<FormOptions>(options =>
    options.MultipartBodyLengthLimit = 5 * 1024 * 1024);

builder.Services
    .AddControllers()
    .ConfigureApiBehaviorOptions(options =>
    {
        options.InvalidModelStateResponseFactory = context =>
        {
            var errors = context.ModelState
                .Where(entry => entry.Value?.Errors.Count > 0)
                .ToDictionary(
                    entry => entry.Key,
                    entry => entry.Value!.Errors
                        .Select(error => string.IsNullOrWhiteSpace(error.ErrorMessage)
                            ? "The submitted value is invalid."
                            : error.ErrorMessage)
                        .ToArray());
            return new BadRequestObjectResult(new
            {
                message = "Please correct the submitted fields.",
                errors
            });
        };
    });

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseNpgsql(
        builder.Configuration.GetConnectionString("DefaultConnection")
    )
);

builder.Services.AddScoped<IPasswordHasher<User>, PasswordHasher<User>>();
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<DoctorService>();
builder.Services.AddScoped<UserManagementService>();
builder.Services.AddScoped<PhotoStorageService>();
builder.Services.AddScoped<PatientRegistrationService>();
builder.Services.AddScoped<PatientManagementService>();
builder.Services.AddScoped<IPatientPortalService, PatientPortalService>();
builder.Services.AddScoped<FileService>(); // P4
builder.Services.AddScoped<DoctorPatientAccessService>();
builder.Services.AddScoped<VisitService>(); // P3
builder.Services.AddScoped<FollowUpService>();
builder.Services.AddScoped<StatsService>(); // P5
builder.Services.AddScoped<ContactService>(); // P5
builder.Services.AddScoped<AppointmentService>();

var googleCalendarEnabled = builder.Configuration.GetValue<bool>("GoogleCalendar:Enabled");
var credentialsPath = builder.Configuration["GoogleCalendar:CredentialsPath"];
if (googleCalendarEnabled && !string.IsNullOrWhiteSpace(credentialsPath) && File.Exists(credentialsPath))
{
    builder.Services.AddSingleton<ICalendarService>(new GoogleCalendarService(credentialsPath));
}
else
{
    builder.Services.AddSingleton<ICalendarService, FakeCalendarService>();
}

builder.Services.AddAuthentication("CookieAuth")
    .AddCookie("CookieAuth", options =>
    {
        options.Cookie.Name = "DentalClinic.Auth";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.ExpireTimeSpan = TimeSpan.FromHours(8);

        options.Events.OnRedirectToLogin = context =>
        {
            if (context.Request.Path.StartsWithSegments("/api"))
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return Task.CompletedTask;
            }
            context.Response.Redirect("/pages/login.html");
            return Task.CompletedTask;
        };

        options.Events.OnRedirectToAccessDenied = context =>
        {
            if (context.Request.Path.StartsWithSegments("/api"))
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                return Task.CompletedTask;
            }
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return Task.CompletedTask;
        };
    });

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("AdminOnly", policy =>
        policy.RequireRole(nameof(Role.Admin)));

    options.AddPolicy("DoctorOnly", policy =>
        policy.RequireRole(nameof(Role.Doctor)));

    options.AddPolicy("StaffOnly", policy =>
        policy.RequireRole(nameof(Role.Staff)));

    options.AddPolicy("ClinicStaff", policy =>
        policy.RequireRole(nameof(Role.Admin), nameof(Role.Doctor), nameof(Role.Staff)));

    options.AddPolicy("DoctorOrAdmin", policy =>
        policy.RequireRole(nameof(Role.Doctor), nameof(Role.Admin)));

    options.AddPolicy("PatientOnly", policy =>
        policy.RequireRole(nameof(Role.Patient)));
});

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = async (context, cancellationToken) =>
    {
        context.HttpContext.Response.ContentType = "application/json";
        await context.HttpContext.Response.WriteAsJsonAsync(
            new { message = "Too many requests. Please try again later.", errors = new { } },
            cancellationToken);
    };
    options.AddPolicy("PatientPortalAuth", context =>
        RateLimitPartition.GetFixedWindowLimiter(
            context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 5,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                AutoReplenishment = true
            }));
});

builder.Services.AddOpenApi();

var app = builder.Build();

await DbSeeder.SeedAsync(app.Services);

if (app.Environment.IsDevelopment())
{
    await TestDataSeeder.SeedAsync(app.Services); // TEMP: creates a test doctor for local testing - do NOT commit
}

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

app.UseRouting();
app.UseRateLimiter();

// Authentication must run BEFORE static files so we can check the user for /pages/* requests
app.UseAuthentication();
app.UseAuthorization();

// Protect the HTML pages on the server: anonymous users are redirected to the login page.
// Only the pages listed here are public. CSS/JS/images (and index.html) stay public.
var publicPages = new[] { "/pages/login.html", "/pages/register-account.html" };
app.Use(async (context, next) =>
{
    var path = context.Request.Path.Value ?? string.Empty;
    if (path.StartsWith("/pages/", StringComparison.OrdinalIgnoreCase)
        && !publicPages.Contains(path, StringComparer.OrdinalIgnoreCase)
        && context.User.Identity?.IsAuthenticated != true)
    {
        var loginPage = path.Equals("/pages/patient-portal.html", StringComparison.OrdinalIgnoreCase)
            ? "/pages/register-account.html"
            : "/pages/login.html";
        context.Response.Redirect(loginPage);
        return;
    }

    await next();
});

// Patient photos are medical data: only signed-in clinic staff may open them.
app.Use(async (context, next) =>
{
    if (context.Request.Path.StartsWithSegments("/uploads"))
    {
        var user = context.User;
        if (user.Identity?.IsAuthenticated != true)
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return;
        }
        if (!user.IsInRole(nameof(Role.Admin)) && !user.IsInRole(nameof(Role.Doctor)) && !user.IsInRole(nameof(Role.Staff)))
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return;
        }
    }

    await next();
});

app.UseDefaultFiles();
app.UseStaticFiles(new StaticFileOptions
{
    OnPrepareResponse = context =>
    {
        if (context.File.Name.EndsWith(".html", StringComparison.OrdinalIgnoreCase))
        {
            context.Context.Response.Headers.CacheControl = "no-cache";
        }
    }
});

app.MapControllers();

app.Run();

public partial class Program { }
