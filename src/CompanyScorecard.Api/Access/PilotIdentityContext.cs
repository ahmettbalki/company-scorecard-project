using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace CompanyScorecard.Api.Access;

public sealed class PilotIdentityContext(DbContextOptions<PilotIdentityContext> options)
    : IdentityUserContext<PilotUser, Guid>(options)
{
    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.HasDefaultSchema("pilot_identity");

        var user = builder.Entity<PilotUser>();
        user.Ignore(account => account.CanReadScorecard);
        user.Property(account => account.Role).HasConversion<string>().HasMaxLength(16);
        user.HasIndex(account => account.NormalizedEmail).IsUnique();
        user.ToTable(table =>
        {
            table.HasCheckConstraint("valid_pilot_role", """
                "Role" IN ('Owner', 'Sales', 'Finance', 'Viewer')
                """);
            table.HasCheckConstraint("pilot_email_required", """
                "NormalizedEmail" IS NOT NULL
                """);
        });
    }
}

internal sealed class PilotIdentityWebWrites : SaveChangesInterceptor
{
    public static PilotIdentityWebWrites Instance { get; } = new();

    private static readonly HashSet<string> WritableUserProperties =
    [
        nameof(PilotUser.AccessFailedCount),
        nameof(PilotUser.ConcurrencyStamp),
        nameof(PilotUser.LockoutEnd),
        nameof(PilotUser.PasswordHash),
        nameof(PilotUser.SecurityStamp),
    ];

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        RestrictUserUpdates(eventData.Context!);
        return result;
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        RestrictUserUpdates(eventData.Context!);
        return ValueTask.FromResult(result);
    }

    private static void RestrictUserUpdates(DbContext context)
    {
        // Identity marks the whole user as modified even when it only changes a password or lockout state.
        foreach (var entry in context.ChangeTracker.Entries<PilotUser>().Where(user => user.State == EntityState.Modified))
        {
            foreach (var property in entry.Properties)
            {
                if (!WritableUserProperties.Contains(property.Metadata.Name))
                    property.IsModified = false;
            }
        }
    }
}

public sealed class PilotIdentityDesignFactory : IDesignTimeDbContextFactory<PilotIdentityContext>
{
    public PilotIdentityContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<PilotIdentityContext>()
            .UseNpgsql("Host=localhost;Database=pilot_design").Options;
        return new PilotIdentityContext(options);
    }
}
