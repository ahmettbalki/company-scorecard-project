using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace CompanyScorecard.Api.Access.Migrations;

[DbContext(typeof(PilotIdentityContext))]
[Migration("20261212150100_RestrictPilotIdentityWrites")]
public sealed class RestrictPilotIdentityWrites : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        migrationBuilder.Sql("""
            REVOKE UPDATE ON pilot_identity."AspNetUsers" FROM pilot_identity_web;
            GRANT UPDATE ("AccessFailedCount", "ConcurrencyStamp", "LockoutEnd", "PasswordHash", "SecurityStamp")
              ON pilot_identity."AspNetUsers" TO pilot_identity_web;
            """);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.Sql("""
            REVOKE UPDATE ("AccessFailedCount", "ConcurrencyStamp", "LockoutEnd", "PasswordHash", "SecurityStamp")
              ON pilot_identity."AspNetUsers" FROM pilot_identity_web;
            GRANT UPDATE ON pilot_identity."AspNetUsers" TO pilot_identity_web;
            """);
}
