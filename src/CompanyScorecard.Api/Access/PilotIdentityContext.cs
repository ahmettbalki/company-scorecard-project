using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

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

public sealed class PilotIdentityDesignFactory : IDesignTimeDbContextFactory<PilotIdentityContext>
{
    public PilotIdentityContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<PilotIdentityContext>()
            .UseNpgsql("Host=localhost;Database=pilot_design").Options;
        return new PilotIdentityContext(options);
    }
}
