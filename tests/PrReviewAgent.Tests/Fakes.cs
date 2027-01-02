using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using PrReviewAgent.Http;
using PrReviewAgent.Models;
using PrReviewAgent.PullRequests;

namespace PrReviewAgent.Tests;

/// <summary>Вместо сети: отдаёт заготовленные ответы по очереди, последний повторяет.</summary>
class FakeHttp(params Func<HttpResponseMessage>[] answers) : HttpMessageHandler
{
    public int Requests { get; private set; }
    public List<string> Bodies { get; } = [];

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancel)
    {
        if (request.Content is not null) Bodies.Add(await request.Content.ReadAsStringAsync(cancel));
        return answers[Math.Min(Requests++, answers.Length - 1)]();
    }

    public static Func<HttpResponseMessage> Json(string body) => () =>
        new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    public static Func<HttpResponseMessage> Error(int code, string? header = null, string? value = null) => () =>
    {
        var response = new HttpResponseMessage((HttpStatusCode)code) { Content = new StringContent("{}") };
        if (header is not null) response.Headers.Add(header, value);
        return response;
    };

    public static Func<HttpResponseMessage> NoConnection => () => throw new HttpRequestException();
    public static Func<HttpResponseMessage> TimedOut => () => throw new TaskCanceledException();
}

/// <summary>Повтор без настоящих пауз: только записывает, сколько нужно было ждать.</summary>
class FakeDelay
{
    public List<double> Seconds { get; } = [];
    public Retry Retry => new(wait => { Seconds.Add(wait.TotalSeconds); return Task.CompletedTask; });
}

class FakeSource(PullRequest pr) : IPullRequestSource
{
    public int Calls { get; private set; }
    public Task<PullRequest> GetAsync(int number) { Calls++; return Task.FromResult(pr with { Number = number }); }
}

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

static class Sample
{
    public static PullRequest Pr(params ChangedFile[] files) =>
        new(1, "Заголовок", "Описание", "abc", files.Length, false, files);

    public static ChangedFile File(string path, string? diff) => new(path, "modified", 1, 0, diff);
}
