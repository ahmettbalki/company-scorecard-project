using CompanyScorecard.Api.Demo;
using CompanyScorecard.Api.Infrastructure;
using CompanyScorecard.Api.Revenue;
using CompanyScorecard.Api.Scorecard;
using CompanyScorecard.Api.Targets;
using Microsoft.Extensions.FileProviders;
using Npgsql;
using System.Net;

var builder = WebApplication.CreateBuilder(args);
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
        ?? throw new InvalidOperationException("The demo PostgreSQL connection is required.");
    return NpgsqlDataSource.Create(connectionString);
});
builder.Services.AddSingleton<PostgresReadSession>();
builder.Services.AddSingleton<TargetQueries>();
builder.Services.AddSingleton<CollectionQueries>();
builder.Services.AddSingleton<ScorecardReadService>();

var app = builder.Build();
app.UseExceptionHandler();

if (DemoAccess.IsEnabled(app.Environment.EnvironmentName, app.Configuration.GetValue<bool>("Demo:Enabled")))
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

app.Run();

public partial class Program { }
