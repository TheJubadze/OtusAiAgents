using System.Text.Json.Nodes;

namespace PrReviewAgent.Tools;

/// <summary>Ошибка, о которой нужно сообщить модели: код, что случилось и что делать дальше.</summary>
class ToolException(string code, string message, string hint) : Exception(message)
{
    public string Code => code;
    public string Hint => hint;

    public static JsonObject ToResult(string code, string message, string hint) => new()
    {
        ["status"] = "ERROR",
        ["error"] = code,
        ["message"] = message,
        ["hint"] = hint
    };
}
