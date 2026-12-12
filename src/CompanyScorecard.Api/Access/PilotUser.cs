using Microsoft.AspNetCore.Identity;

namespace CompanyScorecard.Api.Access;

public enum PilotRole
{
    Owner,
    Sales,
    Finance,
    Viewer,
}

public sealed class PilotUser : IdentityUser<Guid>
{
    public Guid OrganizationId { get; set; }
    public PilotRole Role { get; set; }
    public bool MembershipActive { get; set; } = true;

    public bool CanReadScorecard => Role is PilotRole.Owner or PilotRole.Finance or PilotRole.Viewer;
    public bool CanManageTargets => Role is PilotRole.Owner;
}
