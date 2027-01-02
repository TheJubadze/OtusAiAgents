using System.Text.Json.Nodes;

namespace PrReviewAgent.Models;

/// <summary>Языковая модель. Сейчас это OpenRouter, позже можно подключить другую.</summary>
interface IChatModel
{
    Task<JsonObject> AskAsync(JsonArray messages, string toolSchema);
}
