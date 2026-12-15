namespace Vet360.Web.Services.AI;

public sealed record PendingAppointmentView(
    string ConfirmationId, string Pet, string Veterinarian, string Service,
    string Date, string Time, int DurationMinutes, decimal Price, DateTimeOffset ExpiresUtc);

public sealed record AssistantReply(
    bool Success, string Message, string ChatId, PendingAppointmentView? Confirmation = null,
    string? ErrorCode = null, bool Configured = true);

public interface IAiAssistantService
{
    bool IsConfigured { get; }
    Task<AssistantReply> ChatAsync(string userId, string? chatId, string message, CancellationToken cancellationToken);
    Task<AssistantReply> ConfirmAsync(string userId, string chatId, string confirmationId, CancellationToken cancellationToken);
    void Reset(string userId, string chatId);
}

public interface IMcpClientService
{
    Task<System.Text.Json.JsonElement> CallToolAsync(string name, object arguments, CancellationToken cancellationToken);
}
