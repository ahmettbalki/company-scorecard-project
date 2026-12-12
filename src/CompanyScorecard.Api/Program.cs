using CompanyScorecard.Api.Access;
using CompanyScorecard.Api.Demo;
using CompanyScorecard.Api.Infrastructure;
using CompanyScorecard.Api.Revenue;
using CompanyScorecard.Api.Scorecard;
using CompanyScorecard.Api.Targets;
using Microsoft.Extensions.FileProviders;
using Npgsql;
using System.Net;

var operatorArgs = args.FirstOrDefault() == "pilot-admin" ? args[1..] : null;
var builder = WebApplication.CreateBuilder(operatorArgs is null ? args : []);
builder.AddPilotAccess(operatorArgs is not null);
builder.WebHost.ConfigureKestrel(options =>
{
    if (DemoAccess.IsEnabled(builder.Environment.EnvironmentName, builder.Configuration.GetValue<bool>("Demo:Enabled")))
        options.Listen(IPAddress.Loopback, 0);
});
builder.Services.AddProblemDetails();
builder.Services.AddSingleton(provider =>
{
    var configuration = provider.GetRequiredService<IConfiguration>();
    var connectionString = configuration.GetConnectionString("Scorecard")
        ?? throw new InvalidOperationException("The scorecard PostgreSQL connection is required.");
    return NpgsqlDataSource.Create(connectionString);
});
builder.Services.AddSingleton<PostgresReadSession>();
builder.Services.AddSingleton<PilotOrganizationQueries>();
builder.Services.AddSingleton<TargetQueries>();
builder.Services.AddSingleton<CollectionQueries>();
builder.Services.AddSingleton<ScorecardReadService>();
builder.Services.AddSingleton(provider =>
{
    var configuration = provider.GetRequiredService<IConfiguration>();
    var connectionString = configuration.GetConnectionString("PilotTargets")
        ?? throw new InvalidOperationException("The pilot target PostgreSQL connection is required.");
    return new MonthlyTargetStore(NpgsqlDataSource.Create(connectionString));
});
builder.Services.AddSingleton<MonthlyTargetService>();
builder.Services.AddSingleton(TimeProvider.System);

var app = builder.Build();
if (operatorArgs is not null)
{
    await using var scope = app.Services.CreateAsyncScope();
    Environment.ExitCode = await PilotAdmin.RunAsync(scope.ServiceProvider, operatorArgs, Console.Out);
    await app.DisposeAsync();
    return;
}
var pilotEnabled = app.Configuration.GetValue<bool>("Pilot:Enabled");
var demoEnabled = DemoAccess.IsEnabled(app.Environment.EnvironmentName, app.Configuration.GetValue<bool>("Demo:Enabled"));
if (pilotEnabled && demoEnabled)
    throw new InvalidOperationException("Pilot and demo cannot be enabled together.");
if (pilotEnabled && (string.IsNullOrWhiteSpace(app.Configuration["Pilot:KeyDirectory"])
    || string.IsNullOrWhiteSpace(app.Configuration.GetConnectionString("PilotIdentity"))
    || string.IsNullOrWhiteSpace(app.Configuration.GetConnectionString("Scorecard"))))
    throw new InvalidOperationException("Pilot key storage and database connections are required.");

app.UseExceptionHandler();

if (demoEnabled)
{
    app.Use(async (context, next) =>
    {
        if (!DemoAccess.AllowsAddress(context.Connection.RemoteIpAddress)
            || !DemoAccess.AllowsHost(context.Request.Host.Host))
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }

        await next(context);
    });

    if (app.Configuration["Demo:WebRoot"] is { } webRoot)
    {
        var files = new PhysicalFileProvider(Path.GetFullPath(webRoot));
        app.Lifetime.ApplicationStopped.Register(files.Dispose);
        app.UseFileServer(new FileServerOptions { FileProvider = files });
    }

    app.MapGet("/api/demo/scorecard", async (
        ScorecardReadService scorecard, CancellationToken cancellationToken) =>
    {
        try
        {
            return Results.Ok(await scorecard.ReadAsync(DemoAccess.OrganizationId, DemoAccess.Month, cancellationToken));
        }
        catch (NpgsqlException)
        {
            return Results.Problem(
                title: "Scorecard data is unavailable.",
                statusCode: StatusCodes.Status503ServiceUnavailable,
                extensions: new Dictionary<string, object?> { ["code"] = "scorecard_data_unavailable" });
        }
    });

    if (app.Configuration["Demo:AddressFile"] is { } addressFile)
        app.Lifetime.ApplicationStarted.Register(() => File.WriteAllText(addressFile, app.Urls.Single()));
}

if (pilotEnabled)
{
    app.UseHsts();
    app.Use(async (context, next) =>
    {
        if (!context.Request.IsHttps)
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            return;
        }

        context.Response.Headers["Referrer-Policy"] = "no-referrer";
        if (context.Request.Path.StartsWithSegments("/api/pilot")
            || context.Request.Path.StartsWithSegments("/parola-belirle"))
            context.Response.Headers.CacheControl = "no-store";
        await next(context);
    });
    app.UseAuthentication();
    app.UseRateLimiter();
    app.UseAuthorization();
    app.MapPilotEndpoints(!string.IsNullOrWhiteSpace(app.Configuration.GetConnectionString("PilotTargets")));

    var configuredWebRoot = app.Configuration["Pilot:WebRoot"]
        ?? throw new InvalidOperationException("Pilot:WebRoot is required.");
    var files = new PhysicalFileProvider(Path.GetFullPath(configuredWebRoot));
    app.Lifetime.ApplicationStopped.Register(files.Dispose);
    var index = files.GetFileInfo("index.html").PhysicalPath
        ?? throw new InvalidOperationException("The pilot web application has not been built.");
    app.UseStaticFiles(new StaticFileOptions { FileProvider = files });
    app.MapGet("/", () => Results.Redirect("/karne"));
    app.MapGet("/karne", () => Results.File(index, "text/html; charset=utf-8"));
    app.MapGet("/hedefler", () => Results.File(index, "text/html; charset=utf-8"));
    app.MapGet("/parola-belirle", () => Results.File(index, "text/html; charset=utf-8"));
}

app.Run();

public partial class Program { }
