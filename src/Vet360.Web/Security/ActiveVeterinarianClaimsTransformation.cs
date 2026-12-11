using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;
using Vet360.Web.Authorization;
using Vet360.Web.Data;

namespace Vet360.Web.Security;

public sealed class ActiveVeterinarianClaimsTransformation(ApplicationDbContext database)
    : IClaimsTransformation
{
    public async Task<ClaimsPrincipal> TransformAsync(ClaimsPrincipal principal)
    {
        if (!principal.IsInRole(RoleNames.Veterinarian))
        {
            return principal;
        }

        var userId = principal.FindFirstValue(ClaimTypes.NameIdentifier);
        var isActive = userId is not null
            && await database.Veterinarians.AsNoTracking()
                .AnyAsync(veterinarian =>
                    veterinarian.ApplicationUserId == userId && veterinarian.IsActive);
        if (isActive)
        {
            return principal;
        }

        var transformed = new ClaimsPrincipal(
            principal.Identities.Select(identity => new ClaimsIdentity(identity)));
        foreach (var identity in transformed.Identities)
        {
            var veterinarianRoles = identity.FindAll(identity.RoleClaimType)
                .Where(claim => claim.Value == RoleNames.Veterinarian)
                .ToList();
            foreach (var claim in veterinarianRoles)
            {
                identity.RemoveClaim(claim);
            }
        }

        return transformed;
    }
}
