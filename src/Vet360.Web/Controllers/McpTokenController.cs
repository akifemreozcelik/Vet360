using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Vet360.Web.Authorization;
using Vet360.Web.Models.Entities;
using Vet360.Web.Security;

namespace Vet360.Web.Controllers;

[Authorize(Roles = RoleNames.Member), Route("mcp-token"), ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class McpTokenController(UserManager<ApplicationUser> users, McpTokenService tokens) : Controller
{
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create()
    {
        var user = await users.FindByIdAsync(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        if (user is null) return Unauthorized();
        return Json(new { accessToken = tokens.Create(user.Id, user.SecurityStamp ?? string.Empty), expiresIn = 900 });
    }
}
