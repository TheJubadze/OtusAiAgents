using System.Text.Json;
using System.Text.Json.Nodes;
using PrReviewAgent.Common;
using PrReviewAgent.PullRequests;

namespace PrReviewAgent.Tools.GetPrChanges;

/// <summary>Проверяет аргументы, получает PR из источника и готовит ответ для модели.</summary>
class GetPrChangesTool(IPullRequestSource source)
{
    const int MaxDiffPerFile = 6_000;    // символов на файл, когда запрошены все файлы
    const int MaxDiffTotal = 30_000;     // символов diff на весь ответ
    const int MaxDescription = 2_000;    // символов описания PR

    public const string Name = "get_pr_changes";

    // Один и тот же аргумент дважды – ошибка, а не повод угадывать, какой из них верный.
    static readonly JsonDocumentOptions NoDuplicates = new() { AllowDuplicateProperties = false };

    /// <summary>JSON-схема: как модели вызывать инструмент.</summary>
    public static readonly string Schema = EmbeddedText.Read("get_pr_changes.json");

    public async Task<JsonObject> ExecuteAsync(string argumentsJson)
    {
        try
        {
            var (number, path) = ParseArguments(argumentsJson);
            var pr = await source.GetAsync(number);
            return BuildResult(pr, path);
        }
        catch (ToolException e)
        {
            // Ошибка – тоже ответ: модель узнаёт, что случилось и что делать дальше.
            return ToolException.ToResult(e.Code, e.Message, e.Hint);
        }
        catch (Exception e)
        {
            // Непредвиденное, например GitHub изменил формат ответа. Подробности – человеку, а не модели.
            Console.Error.WriteLine($"[сбой инструмента: {e.GetType().Name}: {e.Message}]");
            return ToolException.ToResult("UNEXPECTED", "Внутренняя ошибка инструмента.",
                "Не повторяй вызов. Сообщи пользователю, что получить PR не удалось.");
        }
    }

    // Модель может прислать что угодно, поэтому схема проверяется ещё раз в коде.
    static (int Number, string? Path) ParseArguments(string json)
    {
        const string hint = "Исправь аргументы по схеме и вызови инструмент снова.";

        JsonObject arguments;
        try
        {
            arguments = JsonNode.Parse(json, documentOptions: NoDuplicates) as JsonObject
                ?? throw new ToolException("VALIDATION", "Аргументы должны быть JSON-объектом.", hint);
        }
        catch (JsonException)
        {
            throw new ToolException("VALIDATION", "Аргументы – невалидный JSON.", hint);
        }

        foreach (var (name, _) in arguments)
            if (name is not ("pr_number" or "path"))
                throw new ToolException("VALIDATION", $"Неизвестный аргумент: {name}.", hint);

        if (arguments["pr_number"] is not JsonValue numberValue
            || !numberValue.TryGetValue<int>(out var number) || number < 1)
            throw new ToolException("VALIDATION", "pr_number должен быть целым числом от 1.", hint);

        if (!arguments.ContainsKey("path"))
            throw new ToolException("VALIDATION", "Не передан path: укажи путь или null.", hint);

        string? path = null;
        if (arguments["path"] is { } pathNode
            && (pathNode is not JsonValue pathValue || !pathValue.TryGetValue(out path) || path.Length == 0))
            throw new ToolException("VALIDATION", "path должен быть непустой строкой или null.", hint);

        return (number, path);
    }

    static JsonObject BuildResult(PullRequest pr, string? path)
    {
        var files = path is null ? pr.Files : pr.Files.Where(f => f.Path == path).ToList();
        if (path is not null && files.Count == 0)
            throw new ToolException("NOT_FOUND", $"Файла {path} нет среди изменений PR {pr.Number}.",
                "Вызови инструмент с path = null и возьми путь из списка files.");

        var perFile = path is null ? MaxDiffPerFile : MaxDiffTotal;
        var left = MaxDiffTotal;
        var description = Cut(pr.Description, MaxDescription);
        var descriptionCut = description!.Length < pr.Description.Length;
        var truncated = pr.HasMoreFiles || descriptionCut;
        var items = new JsonArray();

        foreach (var file in files)
        {
            var diff = Cut(file.Diff, Math.Min(perFile, left));
            var cut = diff?.Length < file.Diff?.Length;
            left -= diff?.Length ?? 0;
            truncated |= cut;

            items.Add(new JsonObject
            {
                ["path"] = file.Path,
                ["change"] = file.Change,
                ["added"] = file.Added,
                ["deleted"] = file.Deleted,
                ["diff"] = diff,                 // null: бинарный или слишком большой файл
                ["diff_truncated"] = cut
            });
        }

        return new JsonObject
        {
            ["status"] = "OK",
            ["pr_number"] = pr.Number,
            ["title"] = pr.Title,
            ["description"] = description,
            ["description_truncated"] = descriptionCut,
            ["commit"] = pr.Commit,
            ["files_total"] = pr.FilesTotal,
            ["files"] = items,
            ["truncated"] = truncated
        };
    }

    // Обрезает по границе строки, чтобы модель не увидела половину строки кода.
    static string? Cut(string? text, int max)
    {
        if (text is null || text.Length <= max) return text;
        if (max <= 0) return "";
        var end = text.LastIndexOf('\n', max - 1);
        return end < 0 ? "" : text[..end];
    }
}
