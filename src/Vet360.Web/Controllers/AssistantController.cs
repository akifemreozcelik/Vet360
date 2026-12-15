using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Vet360.Web.Authorization;
using Vet360.Web.Services.AI;

namespace Vet360.Web.Controllers;

[Authorize(Roles = RoleNames.Member), ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AssistantController(IAiAssistantService assistant) : Controller
{
    [HttpGet]
    public IActionResult Index() { ViewBag.Configured = assistant.IsConfigured; return View(); }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Message([FromBody] AssistantMessageRequest request, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid) return BadRequest(new { message = "Mesaj 1-1000 karakter olmalıdır." });
        var result = await assistant.ChatAsync(UserId(), request.ChatId, request.Message, cancellationToken);
        return result.Success ? Ok(result) : StatusCode(Status(result.ErrorCode), result);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Confirm([FromBody] AssistantConfirmRequest request, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid) return BadRequest(new { message = "Onay bilgisi geçersiz." });
        var result = await assistant.ConfirmAsync(UserId(), request.ChatId, request.ConfirmationId, cancellationToken);
        return result.Success ? Ok(result) : Conflict(result);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult Reset([FromBody] AssistantResetRequest request)
    {
        if (!string.IsNullOrWhiteSpace(request.ChatId)) assistant.Reset(UserId(), request.ChatId); return NoContent();
    }

    private string UserId() => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? throw new UnauthorizedAccessException();
    private static int Status(string? code) => code switch
    {
        "gemini_400" => 400,
        "gemini_403" => 403,
        "gemini_404" => 404,
        "rate_limited" or "gemini_429" => 429,
        "not_configured" or "gemini_503" => 503,
        "timeout" => 504,
        _ => 502
    };
}

public sealed record AssistantMessageRequest([Required, StringLength(1000, MinimumLength = 1)] string Message, [StringLength(32, MinimumLength = 32)] string? ChatId);
public sealed record AssistantConfirmRequest([Required, StringLength(32, MinimumLength = 32)] string ChatId, [Required, StringLength(32, MinimumLength = 32)] string ConfirmationId);
public sealed record AssistantResetRequest([StringLength(32, MinimumLength = 32)] string ChatId);
