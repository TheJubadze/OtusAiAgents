using System.Text.Json.Nodes;
using PrReviewAgent.Models;

namespace PrReviewAgent.Tests.Fakes;

/// <summary>Модель с заранее известными ответами. Помнит последнюю переписку.</summary>
class FakeModel(Func<int, JsonObject> answer) : IChatModel
{
    public int Calls { get; private set; }
    public JsonArray Messages { get; private set; } = [];

    public Task<JsonObject> AskAsync(JsonArray messages, string toolSchema)
    {
        Messages = messages;
        return Task.FromResult(answer(++Calls));
    }

    /// <summary>Что инструмент вернул модели последним.</summary>
    public JsonNode LastToolResult =>
        JsonNode.Parse((string)Messages.Last(m => (string?)m!["role"] == "tool")!["content"]!)!;

    public static JsonObject Say(string text) => new() { ["role"] = "assistant", ["content"] = text };

    public static JsonObject Call(string arguments, string name = "get_pr_changes") => new()
    {
        ["role"] = "assistant",
        ["tool_calls"] = new JsonArray(new JsonObject
        {
            ["id"] = "call",
            ["type"] = "function",
            ["function"] = new JsonObject { ["name"] = name, ["arguments"] = arguments }
        })
    };
}
