using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Vet360.Web.Authorization;
using Vet360.Web.Data;
using Vet360.Web.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace Vet360.Web.Security;

public sealed class McpBearerAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    McpTokenService tokens,
    UserManager<ApplicationUser> users,
    ApplicationDbContext database)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "McpBearer";

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var header = Request.Headers.Authorization.ToString();
        if (!header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            return AuthenticateResult.NoResult();

        var payload = tokens.Validate(header[7..].Trim());
        if (payload is null) return AuthenticateResult.Fail("Geçersiz veya süresi dolmuş MCP tokenı.");
        var user = await users.FindByIdAsync(payload.UserId);
        if (user is null || !string.Equals(user.SecurityStamp, payload.SecurityStamp, StringComparison.Ordinal))
            return AuthenticateResult.Fail("MCP tokenı artık geçerli değil.");

        var roles = await users.GetRolesAsync(user);
        if (roles.Contains(RoleNames.Veterinarian)
            && !await database.Veterinarians.AsNoTracking().AnyAsync(x => x.ApplicationUserId == user.Id && x.IsActive))
            return AuthenticateResult.Fail("Hesap aktif değil.");

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id),
            new(ClaimTypes.Name, user.UserName ?? user.Id)
        };
        claims.AddRange(roles.Select(role => new Claim(ClaimTypes.Role, role)));
        return AuthenticateResult.Success(new AuthenticationTicket(
            new ClaimsPrincipal(new ClaimsIdentity(claims, SchemeName)), SchemeName));
    }

    protected override Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        Response.StatusCode = StatusCodes.Status401Unauthorized;
        Response.Headers.WWWAuthenticate = "Bearer";
        return Task.CompletedTask;
    }
}
