using System.Text.Json;

namespace Vet360.Web.Services.AI;

internal sealed class ConversationHistory(int maxTurns = 12)
{
    private readonly List<List<JsonElement>> turns = [];
    private List<JsonElement>? currentTurn;

    public SemaphoreSlim Gate { get; } = new(1, 1);

    public void StartTurn(string message)
    {
        if (currentTurn is not null)
        {
            throw new InvalidOperationException("Önceki sohbet turu tamamlanmadı.");
        }

        currentTurn = [JsonSerializer.SerializeToElement(new
        {
            role = "user",
            parts = new[] { new { text = message } }
        })];
        turns.Add(currentTurn);
        while (turns.Count > maxTurns)
        {
            turns.RemoveAt(0);
        }
    }

    public void AddToolExchange(JsonElement modelContent, IReadOnlyList<ToolResult> results)
    {
        Current().Add(modelContent.Clone());
        Current().Add(JsonSerializer.SerializeToElement(new
        {
            role = "user",
            parts = results.Select(result => new
            {
                functionResponse = new { name = result.Name, response = result.Response }
            }).ToArray()
        }));
    }

    public void Complete(JsonElement modelContent)
    {
        Current().Add(modelContent.Clone());
        currentTurn = null;
    }

    public void CompleteWithText(string text)
    {
        Current().Add(JsonSerializer.SerializeToElement(new
        {
            role = "model",
            parts = new[] { new { text } }
        }));
        currentTurn = null;
    }

    public void RollbackCurrentTurn()
    {
        if (currentTurn is null)
        {
            return;
        }

        turns.Remove(currentTurn);
        currentTurn = null;
    }

    public JsonElement[] Snapshot() => turns.SelectMany(turn => turn).Select(content => content.Clone()).ToArray();

    private List<JsonElement> Current() => currentTurn
        ?? throw new InvalidOperationException("Etkin sohbet turu bulunamadı.");
}

internal sealed record ToolResult(string Name, JsonElement Response);
