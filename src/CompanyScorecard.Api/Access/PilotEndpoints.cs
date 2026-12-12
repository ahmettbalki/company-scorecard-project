using System.ComponentModel.DataAnnotations;
using CompanyScorecard.Api.Scorecard;
using CompanyScorecard.Api.Targets;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Identity;
using Npgsql;

namespace CompanyScorecard.Api.Access;

public static class PilotEndpoints
{
    private static readonly EmailAddressAttribute EmailAddress = new();
    private static readonly PilotUser DummyUser = new();
    private static readonly Lazy<string> DummyHash = new(() =>
        new PasswordHasher<PilotUser>().HashPassword(DummyUser, Guid.NewGuid().ToString("N")));

    public static void MapPilotEndpoints(this WebApplication app, bool targetsEnabled)
    {
        var api = app.MapGroup("/api/pilot");
        api.MapGet("/csrf", (HttpContext context, IAntiforgery csrf) =>
            Results.Ok(new { token = csrf.GetAndStoreTokens(context).RequestToken }));
        api.MapPost("/login", (LoginInput input, UserManager<PilotUser> users, SignInManager<PilotUser> signIn) =>
            LoginAsync(input, users, signIn, targetsEnabled)).RequireRateLimiting(PilotAccess.CredentialRateLimit)
            .AddEndpointFilter(ValidateCsrfAsync);
        api.MapPost("/password", SetPasswordAsync).RequireRateLimiting(PilotAccess.CredentialRateLimit)
            .AddEndpointFilter(ValidateCsrfAsync);
        api.MapPost("/logout", async (SignInManager<PilotUser> signIn) =>
        {
            await signIn.SignOutAsync();
            return Results.NoContent();
        }).RequireAuthorization().AddEndpointFilter(ValidateCsrfAsync);

        api.MapGet("/session", (HttpContext context) =>
            Session(PilotAccess.Member(context), targetsEnabled))
            .RequireAuthorization();
        api.MapGet("/scorecard", ReadScorecardAsync).RequireAuthorization();
        if (targetsEnabled)
            api.MapMonthlyTargetEndpoints();
    }

    internal static async ValueTask<object?> ValidateCsrfAsync(
        EndpointFilterInvocationContext invocation, EndpointFilterDelegate next)
    {
        var context = invocation.HttpContext;
        var csrf = context.RequestServices.GetRequiredService<IAntiforgery>();
        if (!await csrf.IsRequestValidAsync(context))
            return Problem(400, "pilot_request_invalid");
        return await next(invocation);
    }

    private static async Task<IResult> LoginAsync(
        LoginInput input, UserManager<PilotUser> users, SignInManager<PilotUser> signIn, bool targetsEnabled)
    {
        var email = input.Email?.Trim();
        if (email is not { Length: > 0 and <= 256 } || !EmailAddress.IsValid(email)
            || input.Password is not { Length: > 0 and <= 256 })
            return Problem(400, "pilot_login_input_invalid");

        try
        {
            var user = await users.FindByEmailAsync(email);
            if (user is { MembershipActive: true, PasswordHash: not null })
            {
                var result = await signIn.PasswordSignInAsync(user, input.Password, false, true);
                if (result.Succeeded)
                    return Session(user, targetsEnabled);
            }
            else
            {
                users.PasswordHasher.VerifyHashedPassword(DummyUser, DummyHash.Value, input.Password);
            }

            return Problem(401, "pilot_login_invalid");
        }
        catch (NpgsqlException)
        {
            return Problem(503, "pilot_login_unavailable");
        }
    }

    private static async Task<IResult> SetPasswordAsync(PasswordInput input, UserManager<PilotUser> users)
    {
        if (input.AccountId == Guid.Empty || input.Proof is not { Length: > 0 and <= 4096 })
            return Problem(400, "pilot_password_link_invalid");
        if (input.Password is not { Length: >= 12 and <= 256 })
            return Problem(400, "pilot_password_invalid");

        var user = await users.FindByIdAsync(input.AccountId.ToString());
        if (user is not { MembershipActive: true })
            return Problem(400, "pilot_password_link_invalid");

        var result = await users.ResetPasswordAsync(user, input.Proof, input.Password);
        if (result.Succeeded)
            return Results.NoContent();

        return result.Errors.All(error => error.Code.StartsWith("Password", StringComparison.Ordinal))
            ? Problem(400, "pilot_password_invalid")
            : Problem(400, "pilot_password_link_invalid");
    }

    private static async Task<IResult> ReadScorecardAsync(
        HttpContext context, ScorecardReadService scorecard, CancellationToken cancellationToken)
    {
        var member = PilotAccess.Member(context);
        if (!member.CanReadScorecard)
            return Problem(403, "pilot_scorecard_forbidden");

        try
        {
            var (organization, snapshot) = await scorecard.ReadCurrentAsync(member.OrganizationId, cancellationToken);
            return Results.Ok(new { organization, scorecard = snapshot });
        }
        catch (NpgsqlException)
        {
            return Problem(503, "scorecard_data_unavailable");
        }
    }

    private static IResult Problem(int status, string code) =>
        Results.Problem(statusCode: status, extensions: new Dictionary<string, object?> { ["code"] = code });

    private static IResult Session(PilotUser user, bool targetsEnabled) => Results.Ok(new
    {
        canReadScorecard = user.CanReadScorecard,
        canManageTargets = targetsEnabled && user.CanManageTargets,
        targetScope = targetsEnabled && user.CanManageTargets ? user.TargetScope() : null,
    });

    private sealed record LoginInput(string? Email, string? Password);
    private sealed record PasswordInput(Guid AccountId, string? Proof, string? Password);
}
