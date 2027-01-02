using System.Text.Json.Nodes;
using PrReviewAgent.Common;
using PrReviewAgent.Http;
using PrReviewAgent.Models;
using PrReviewAgent.Tests.Fakes;
using PrReviewAgent.Tools.GetPrChanges;
using static PrReviewAgent.Tests.Fakes.FakeHttp;

namespace PrReviewAgent.Tests.Models;

public class OpenRouterModelTests
{
    readonly FakeDelay delay = new();

    Task<JsonObject> Ask(FakeHttp http) =>
        new OpenRouterModel("https://model.test", "key", "some/model", delay.Retry, http)
            .AskAsync([new JsonObject { ["role"] = "user", ["content"] = "Привет" }], GetPrChangesTool.Schema);

    static Func<HttpResponseMessage> Answer(string finishReason) =>
        Json("""{"choices": [{"finish_reason": "REASON", "message": {"role": "assistant", "content": "Ответ"}}]}"""
            .Replace("REASON", finishReason));

    [Fact]
    public async Task Sends_model_messages_and_tool()
    {
        var http = new FakeHttp(Answer("stop"));

        Assert.Equal("Ответ", (string?)(await Ask(http))["content"]);

        var request = JsonNode.Parse(http.Bodies.Single())!;
        Assert.Equal("some/model", (string?)request["model"]);
        Assert.Equal("Привет", (string?)request["messages"]![0]!["content"]);
        Assert.Equal("get_pr_changes", (string?)request["tools"]![0]!["function"]!["name"]);
    }

    [Fact]
    public async Task Cut_answer_is_marked() =>
        Assert.Contains("Ответ обрезан", (string?)(await Ask(new FakeHttp(Answer("length"))))["content"]);

    [Fact]
    public async Task Waits_as_long_as_the_service_asks()
    {
        await Ask(new FakeHttp(Error(429, "Retry-After", "7"), Answer("stop")));

        Assert.Equal([7], delay.Seconds);
    }

    [Theory]
    [InlineData(400, "MODEL", 1)]
    [InlineData(401, "ключ", 1)]
    [InlineData(402, "средства", 1)]
    [InlineData(403, "доступ", 1)]
    [InlineData(429, "слишком много", 3)]
    [InlineData(503, "сбой", 3)]
    public async Task Errors_are_explained(int code, string expected, int requests)
    {
        var http = new FakeHttp(Error(code));

        var error = await Assert.ThrowsAsync<ModelException>(() => Ask(http));

        Assert.Contains(expected, error.Message);
        Assert.Equal(requests, http.Requests);
    }

    public static TheoryData<string, string> BrokenAnswers => new()
    {
        { "<html>", "непонятный" },
        { """{"error": {"code": 502, "message": "x"}}""", "502" },
        { """{"error": "x"}""", "неизвестная ошибка" },
        { """{"choices": []}""", "нет сообщения" },
        { """{"choices": [1]}""", "нет сообщения" },
        { "{}", "нет сообщения" },
        { "[]", "нет сообщения" }
    };

    [Theory, MemberData(nameof(BrokenAnswers))]
    public async Task Broken_answers_are_explained(string body, string expected)
    {
        var error = await Assert.ThrowsAsync<ModelException>(() => Ask(new FakeHttp(Json(body))));

        Assert.Contains(expected, error.Message);
    }

    [Fact]
    public async Task Connection_problems_are_explained()
    {
        Assert.Contains("нет связи", (await Assert.ThrowsAsync<ModelException>(() => Ask(new FakeHttp(NoConnection)))).Message);
        Assert.Contains("не дождались", (await Assert.ThrowsAsync<ModelException>(() => Ask(new FakeHttp(TimedOut)))).Message);
    }
}
