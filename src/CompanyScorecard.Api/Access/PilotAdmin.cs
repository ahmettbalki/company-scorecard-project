using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace CompanyScorecard.Api.Access;

public static class PilotAdmin
{
    public static async Task<int> RunAsync(IServiceProvider services, string[] args, TextWriter output)
    {
        var users = services.GetRequiredService<UserManager<PilotUser>>();
        var database = services.GetRequiredService<PilotIdentityContext>();
        var configuration = services.GetRequiredService<IConfiguration>();
        try
        {
            switch (args)
            {
                case ["create-organization", var name, var currency, var timeZone]
                    when name.Length is > 0 and <= 120 && !string.IsNullOrWhiteSpace(name)
                         && currency.Length == 3 && currency.All(char.IsAsciiLetterUpper)
                         && TimeZoneInfo.TryFindSystemTimeZoneById(timeZone, out _):
                    var organizationId = Guid.NewGuid();
                    await database.Database.ExecuteSqlInterpolatedAsync(
                        $"""INSERT INTO public.organizations (id, name, currency_code, time_zone) VALUES ({organizationId}, {name.Trim()}, {currency}, {timeZone})""");
                    await output.WriteLineAsync(organizationId.ToString());
                    return 0;

                case ["create-account", var id, var email, var role]
                    when Guid.TryParse(id, out var organization) && organization != Guid.Empty
                         && IsEmail(email) && Enum.TryParse<PilotRole>(role, true, out var parsed)
                         && Enum.GetNames<PilotRole>().Contains(role, StringComparer.OrdinalIgnoreCase):
                    if (!TryPilotUrl(configuration, out var setupUrl))
                        break;
                    var account = new PilotUser
                    {
                        Id = Guid.NewGuid(),
                        OrganizationId = organization,
                        Role = parsed,
                        Email = email,
                        UserName = email,
                        EmailConfirmed = true,
                    };
                    var created = await users.CreateAsync(account);
                    if (!created.Succeeded)
                        return await FailedAsync(output);
                    await output.WriteLineAsync(await PasswordLinkAsync(users, account, setupUrl));
                    return 0;

                case ["reset-password", var email] when IsEmail(email):
                    if (!TryPilotUrl(configuration, out var resetUrl))
                        break;
                    var existing = await users.FindByEmailAsync(email);
                    if (existing is not { MembershipActive: true }
                        || !(await users.UpdateSecurityStampAsync(existing)).Succeeded)
                        return await FailedAsync(output);
                    await output.WriteLineAsync(await PasswordLinkAsync(users, existing, resetUrl));
                    return 0;

                case ["revoke", var email] when IsEmail(email):
                    var revoked = await users.FindByEmailAsync(email);
                    if (revoked is null)
                        return await FailedAsync(output);
                    revoked.MembershipActive = false;
                    if (!(await users.UpdateSecurityStampAsync(revoked)).Succeeded)
                        return await FailedAsync(output);
                    return 0;
            }
        }
        catch (Exception error) when (error is NpgsqlException or DbUpdateException)
        {
            return await FailedAsync(output);
        }

        await output.WriteLineAsync(
            "Use create-organization <name> <currency> <IANA-zone>, create-account <organization> <email> <role>, reset-password <email>, or revoke <email>. Password links require Pilot:PublicUrl.");
        return 2;
    }

    private static bool IsEmail(string email) =>
        email.Length is > 0 and <= 256 && new EmailAddressAttribute().IsValid(email);

    private static bool TryPilotUrl(IConfiguration configuration, out Uri url)
    {
        if (Uri.TryCreate(configuration["Pilot:PublicUrl"], UriKind.Absolute, out var origin)
            && origin.Scheme == Uri.UriSchemeHttps && origin.UserInfo.Length == 0
            && origin.AbsolutePath == "/" && origin.Query.Length == 0 && origin.Fragment.Length == 0)
        {
            url = new Uri(origin, "/parola-belirle");
            return true;
        }
        url = null!;
        return false;
    }

    private static async Task<string> PasswordLinkAsync(UserManager<PilotUser> users, PilotUser user, Uri url)
    {
        var proof = await users.GeneratePasswordResetTokenAsync(user);
        return $"{url}#account={user.Id}&proof={Uri.EscapeDataString(proof)}";
    }

    private static async Task<int> FailedAsync(TextWriter output)
    {
        await output.WriteLineAsync("Pilot account operation failed.");
        return 1;
    }
}
