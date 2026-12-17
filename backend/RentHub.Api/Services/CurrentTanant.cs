using RentHub.Application.Interfaces;

namespace RentHub.Api.Services;

public class CurrentTenant : ICurrentTenant
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public CurrentTenant(
        IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    public Guid? OrganizationId =>
        GetClaimId("organizationId");

    public Guid? UserId =>
        GetClaimId("sub");

    private Guid? GetClaimId(string claimType)
    {
        var user = _httpContextAccessor.HttpContext?.User;

        if (user?.Identity?.IsAuthenticated != true)
            return null;

        var claim = user.FindFirst(claimType)?.Value;

        return Guid.TryParse(claim, out var id)
            && id != Guid.Empty
            ? id
            : null;
    }
}