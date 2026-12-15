using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Vet360.Web.Models.Entities;
using Vet360.Web.Security;

namespace Vet360.Web.Services.AI;

public sealed class McpClientService(
    IHttpClientFactory clients, IHttpContextAccessor contextAccessor,
    UserManager<ApplicationUser> users, McpTokenService tokens) : IMcpClientService
{
    public async Task<JsonElement> CallToolAsync(string name, object arguments, CancellationToken cancellationToken)
    {
        var context = contextAccessor.HttpContext ?? throw new InvalidOperationException("MCP isteği bağlamı yok.");
        var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? throw new UnauthorizedAccessException();
        var user = await users.FindByIdAsync(userId) ?? throw new UnauthorizedAccessException();
        var token = tokens.Create(user.Id, user.SecurityStamp ?? string.Empty);
        var endpoint = new Uri($"{context.Request.Scheme}://{context.Request.Host}/mcp");
        using var request = new HttpRequestMessage(HttpMethod.Post, endpoint)
        {
            Content = JsonContent.Create(new { jsonrpc = "2.0", id = Guid.NewGuid().ToString("N"), method = "tools/call", @params = new { name, arguments } })
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Headers.Accept.ParseAdd("application/json"); request.Headers.Accept.ParseAdd("text/event-stream");
        request.Headers.Add("MCP-Protocol-Version", "2025-11-25");
        using var response = await clients.CreateClient("McpLoopback").SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode(); var text = await response.Content.ReadAsStringAsync(cancellationToken);
        if (response.Content.Headers.ContentType?.MediaType == "text/event-stream")
            text = string.Join('\n', text.Split('\n').Where(x => x.StartsWith("data: ")).Select(x => x[6..]));
        using var rpc = JsonDocument.Parse(text);
        var payload = rpc.RootElement.GetProperty("result").GetProperty("content")[0].GetProperty("text").GetString()
            ?? throw new InvalidOperationException("MCP yanıtı geçersiz.");
        using var result = JsonDocument.Parse(payload); return result.RootElement.Clone();
    }
}
