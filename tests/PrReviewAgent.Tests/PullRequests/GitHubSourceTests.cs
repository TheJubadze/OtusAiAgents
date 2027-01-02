using PrReviewAgent.Common;
using PrReviewAgent.Http;
using PrReviewAgent.PullRequests;
using PrReviewAgent.PullRequests.GitHub;
using PrReviewAgent.Tests.Fakes;
using PrReviewAgent.Tools.GetPrChanges;
using static PrReviewAgent.Tests.Fakes.FakeHttp;

namespace PrReviewAgent.Tests.PullRequests;

public class GitHubSourceTests
{
    static readonly Func<HttpResponseMessage> Pr =
        Json("""{"title": "T", "body": null, "head": {"sha": "abc"}, "changed_files": 2}""");

    static readonly Func<HttpResponseMessage> Files =
        Json("""[{"filename": "a.cs", "status": "modified", "additions": 1, "deletions": 2, "patch": "+x"}]""");

    readonly FakeDelay delay = new();

    GitHubSource Source(FakeHttp http) => new("https://github.test", null, "me/repo", delay.Retry, http);

    // Так же, как увидит модель: через инструмент.
    async Task<string?> ErrorOf(FakeHttp http)
    {
        var result = await new GetPrChangesTool(Source(http)).ExecuteAsync("""{"pr_number": 1, "path": null}""");
        return (string?)result["error"];
    }

    [Fact]
    public async Task Reads_pull_request()
    {
        var pr = await Source(new FakeHttp(Pr, Files)).GetAsync(1);

        Assert.Equal(("T", "", "abc"), (pr.Title, pr.Description, pr.Commit));
        Assert.Equal(new ChangedFile("a.cs", "modified", 1, 2, "+x"), pr.Files.Single());
        Assert.True(pr.HasMoreFiles);    // в PR два файла, а GitHub отдал один
    }

    [Fact]
    public async Task Temporary_failures_are_retried()
    {
        Assert.Null(await ErrorOf(new FakeHttp(Error(503), NoConnection, Pr, Files)));
        Assert.Equal([1, 3], delay.Seconds);
    }

    [Fact]
    public async Task Gives_up_after_three_attempts()
    {
        var down = new FakeHttp(Error(500));
        Assert.Equal("TRANSIENT", await ErrorOf(down));
        Assert.Equal(3, down.Requests);

        var offline = new FakeHttp(NoConnection);
        Assert.Equal("TRANSIENT", await ErrorOf(offline));
        Assert.Equal(3, offline.Requests);
    }

    public static TheoryData<string, int, string?, string?> NotRetried => new()
    {
        { "NOT_FOUND", 404, null, null },
        { "PERMISSION", 401, null, null },
        { "PERMISSION", 403, null, null },
        { "RATE_LIMITED", 403, "X-RateLimit-Remaining", "0" },
        { "RATE_LIMITED", 403, "Retry-After", "60" },
        { "RATE_LIMITED", 429, null, null },
        { "TRANSIENT", 503, "Retry-After", "600" },    // просят ждать слишком долго
        { "UNEXPECTED", 418, null, null }
    };

    [Theory, MemberData(nameof(NotRetried))]
    public async Task Permanent_failures_are_not_retried(string expected, int code, string? header, string? value)
    {
        var http = new FakeHttp(Error(code, header, value));

        Assert.Equal(expected, await ErrorOf(http));
        Assert.Equal(1, http.Requests);
    }

    [Fact]
    public async Task Timeout_is_not_retried()
    {
        var http = new FakeHttp(TimedOut);

        Assert.Equal("TRANSIENT", await ErrorOf(http));
        Assert.Equal(1, http.Requests);
    }

    [Theory]
    [InlineData("<html>")]
    [InlineData("""{"unexpected": 1}""")]
    public async Task Strange_answer_does_not_crash_the_tool(string body) =>
        Assert.Equal("UNEXPECTED", await ErrorOf(new FakeHttp(Json(body))));
}
