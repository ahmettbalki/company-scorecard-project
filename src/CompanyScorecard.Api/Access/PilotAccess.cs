using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace CompanyScorecard.Api.Access;

public static class PilotAccess
{
    public const string CredentialRateLimit = "pilot-credentials";

    public static void AddPilotAccess(this WebApplicationBuilder builder, bool operatorMode)
    {
        var identityConnection = operatorMode ? "PilotOperator" : "PilotIdentity";
        builder.Services.AddDataProtection().SetApplicationName("CompanyScorecard.Pilot");
        builder.Services.AddOptions<KeyManagementOptions>().Configure<IConfiguration, ILoggerFactory>(
            (options, configuration, loggerFactory) =>
            {
                if (operatorMode || configuration.GetValue<bool>("Pilot:Enabled"))
                {
                    var directory = configuration["Pilot:KeyDirectory"]
                        ?? throw new InvalidOperationException("Pilot:KeyDirectory is required.");
                    options.XmlRepository = new FileSystemXmlRepository(new DirectoryInfo(directory), loggerFactory);
                }
            });
        builder.Services.AddDbContext<PilotIdentityContext>((services, options) =>
        {
            var connectionString = services.GetRequiredService<IConfiguration>().GetConnectionString(identityConnection)
                ?? throw new InvalidOperationException($"ConnectionStrings:{identityConnection} is required.");
            options.UseNpgsql(connectionString);
            if (!operatorMode)
                options.AddInterceptors(PilotIdentityWebWrites.Instance);
        });
        builder.Services.AddIdentityCore<PilotUser>(options =>
        {
            options.User.RequireUniqueEmail = true;
            options.SignIn.RequireConfirmedEmail = true;
            options.Password.RequiredLength = 12;
            options.Lockout.MaxFailedAccessAttempts = 8;
        })
            .AddEntityFrameworkStores<PilotIdentityContext>()
            .AddSignInManager()
            .AddDefaultTokenProviders();
        builder.Services.Configure<DataProtectionTokenProviderOptions>(options =>
            options.TokenLifespan = TimeSpan.FromMinutes(30));

        builder.Services.AddAuthentication(IdentityConstants.ApplicationScheme).AddIdentityCookies();
        builder.Services.ConfigureApplicationCookie(options =>
        {
            options.Cookie.Name = "__Host-scorecard-pilot";
            options.Cookie.Path = "/";
            options.Cookie.HttpOnly = true;
            options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
            options.Cookie.SameSite = SameSiteMode.Lax;
            options.ExpireTimeSpan = TimeSpan.FromHours(8);
            options.SlidingExpiration = false;
            options.Events.OnRedirectToLogin = context =>
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return Task.CompletedTask;
            };
            options.Events.OnRedirectToAccessDenied = context =>
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                return Task.CompletedTask;
            };
            options.Events.OnValidatePrincipal = async context =>
            {
                var signIn = context.HttpContext.RequestServices.GetRequiredService<SignInManager<PilotUser>>();
                var user = await signIn.ValidateSecurityStampAsync(context.Principal);
                if (user is { MembershipActive: true })
                {
                    context.HttpContext.Items[typeof(PilotUser)] = user;
                    return;
                }

                context.RejectPrincipal();
                await context.HttpContext.SignOutAsync(IdentityConstants.ApplicationScheme);
            };
        });
        builder.Services.AddAuthorization();
        builder.Services.AddAntiforgery(options =>
        {
            options.HeaderName = "X-CSRF-TOKEN";
            options.Cookie.Name = "__Host-scorecard-csrf";
            options.Cookie.Path = "/";
            options.Cookie.HttpOnly = true;
            options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
            options.Cookie.SameSite = SameSiteMode.Strict;
        });
        builder.Services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy(CredentialRateLimit, context => RateLimitPartition.GetFixedWindowLimiter(
                context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = 30,
                    Window = TimeSpan.FromMinutes(1),
                }));
        });
    }

    public static PilotUser Member(HttpContext context) => (PilotUser)context.Items[typeof(PilotUser)]!;
}
