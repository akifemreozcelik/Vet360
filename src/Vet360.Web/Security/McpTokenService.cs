using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;

namespace Vet360.Web.Security;

public sealed record McpTokenPayload(string UserId, string SecurityStamp, DateTimeOffset ExpiresUtc);

public sealed class McpTokenService(IDataProtectionProvider provider)
{
    private readonly IDataProtector protector = provider.CreateProtector("Vet360.Mcp.Bearer.v1");

    public string Create(string userId, string securityStamp)
        => protector.Protect(JsonSerializer.Serialize(new McpTokenPayload(
            userId, securityStamp, DateTimeOffset.UtcNow.AddMinutes(15))));

    public McpTokenPayload? Validate(string token)
    {
        try
        {
            var payload = JsonSerializer.Deserialize<McpTokenPayload>(protector.Unprotect(token));
            return payload is not null && payload.ExpiresUtc > DateTimeOffset.UtcNow ? payload : null;
        }
        catch (Exception exception) when (exception is CryptographicException or JsonException)
        {
            return null;
        }
    }
}
