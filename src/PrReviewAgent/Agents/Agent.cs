using System.Text.Json.Nodes;
using PrReviewAgent.Common;
using PrReviewAgent.Models;
using PrReviewAgent.Tools;
using PrReviewAgent.Tools.GetPrChanges;

namespace PrReviewAgent.Agents;

/// <summary>Цикл Reason → Act → Observe.</summary>
/// <param name="sop">
/// Инструкция, как правильно пользоваться инструментом, или null. Это просьба к модели, а не гарантия,
/// поэтому обязательные ограничения стоят в коде.
/// </param>
class Agent(IChatModel model, GetPrChangesTool tool, string? sop)
{
    const int MaxSteps = 6;

    const string SystemPrompt = """
        Ты помогаешь проводить ревью pull request'ов на C#. Отвечай по-русски.
        """;

    public async Task<string> RunAsync(string question)
    {
        var messages = new JsonArray
        {
            new JsonObject { ["role"] = "system", ["content"] = sop is null ? SystemPrompt : SystemPrompt + "\n\n" + sop },
            new JsonObject { ["role"] = "user", ["content"] = question }
        };
        var alreadyCalled = new HashSet<string>();

        for (var step = 1; step <= MaxSteps; step++)
        {
            // Reason: модель решает, ответить или вызвать инструмент.
            var answer = await model.AskAsync(messages, GetPrChangesTool.Schema);
            messages.Add(answer);

            if (answer["tool_calls"] is not JsonArray { Count: > 0 } calls)
                return (string?)answer["content"] ?? "Модель вернула пустой ответ.";

            foreach (var call in calls)
            {
                var name = (string?)call!["function"]?["name"] ?? "";
                var arguments = (string?)call["function"]?["arguments"] ?? "";
                Log($"шаг {step}: модель вызывает {name} {arguments}");

                // Act: инструмент выполняет код, а не модель.
                var result = await ExecuteAsync(name, arguments, alreadyCalled);
                Log($"шаг {step}: результат {result["status"]} {result["error"]}");

                // Observe: результат возвращается в историю, модель увидит его на следующем шаге.
                messages.Add(new JsonObject
                {
                    ["role"] = "tool",
                    ["tool_call_id"] = (string?)call["id"],
                    ["content"] = result.ToJsonString(Json.Readable)
                });
            }
        }

        return $"Остановлено: за {MaxSteps} шагов модель не дала ответ.";
    }

    async Task<JsonObject> ExecuteAsync(string name, string arguments, HashSet<string> alreadyCalled)
    {
        if (name != GetPrChangesTool.Name)
            return ToolException.ToResult("UNKNOWN_TOOL", $"Инструмента {name} нет.",
                $"Доступен только {GetPrChangesTool.Name}.");

        // Защита от зацикливания. Временные сбои уже повторил код, модели повторять незачем.
        if (!alreadyCalled.Add(arguments))
            return ToolException.ToResult("REPEATED_CALL", "Такой вызов уже был.",
                "Используй прошлый результат или ответь пользователю.");

        return await tool.ExecuteAsync(arguments);
    }

    static void Log(string text) => Console.Error.WriteLine($"[{text}]");
}
