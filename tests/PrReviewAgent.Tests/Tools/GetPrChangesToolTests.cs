using System.Text.Json.Nodes;
using PrReviewAgent.PullRequests;
using PrReviewAgent.Tests.Fakes;
using PrReviewAgent.Tools.GetPrChanges;

namespace PrReviewAgent.Tests.Tools;

public class GetPrChangesToolTests
{
    const string AllFiles = """{"pr_number": 1, "path": null}""";

    static Task<JsonObject> Run(PullRequest pr, string arguments) =>
        new GetPrChangesTool(new FakeSource(pr)).ExecuteAsync(arguments);

    [Fact]
    public void Schema_matches_the_tool()
    {
        var schema = JsonNode.Parse(GetPrChangesTool.Schema)!;
        var parameters = schema["parameters"]!;

        Assert.Equal(GetPrChangesTool.Name, (string?)schema["name"]);
        Assert.Equal(["pr_number", "path"], parameters["properties"]!.AsObject().Select(p => p.Key));
        Assert.Equal(["pr_number", "path"], parameters["required"]!.AsArray().Select(r => (string)r!));
        Assert.False((bool)parameters["additionalProperties"]!);
    }

    [Theory]
    [InlineData("""{"pr_number": -5, "path": null}""")]
    [InlineData("""{"pr_number": 0, "path": null}""")]
    [InlineData("""{"pr_number": 1.5, "path": null}""")]
    [InlineData("""{"pr_number": "1", "path": null}""")]
    [InlineData("""{"pr_number": 99999999999, "path": null}""")]
    [InlineData("""{"path": null}""")]
    [InlineData("""{"pr_number": 1}""")]
    [InlineData("""{"pr_number": 1, "path": ""}""")]
    [InlineData("""{"pr_number": 1, "path": 7}""")]
    [InlineData("""{"pr_number": 1, "path": null, "repo": "other/repo"}""")]
    [InlineData("""{"pr_number": 1, "pr_number": 2, "path": null}""")]
    [InlineData("""{"pr_number": 1,""")]
    [InlineData("[]")]
    [InlineData("null")]
    [InlineData("")]
    public async Task Bad_arguments_are_rejected_before_any_request(string arguments)
    {
        var source = new FakeSource(Sample.Pr());

        var result = await new GetPrChangesTool(source).ExecuteAsync(arguments);

        Assert.Equal("VALIDATION", (string?)result["error"]);
        Assert.Equal(0, source.Calls);
    }

    [Fact]
    public async Task Small_pr_is_returned_whole()
    {
        var result = await Run(Sample.Pr(Sample.File("a.cs", "+x"), Sample.File("logo.png", null)), AllFiles);

        Assert.Equal("OK", (string?)result["status"]);
        Assert.Equal("+x", (string?)result["files"]![0]!["diff"]);
        Assert.Null(result["files"]![1]!["diff"]);
        Assert.False((bool)result["truncated"]!);
    }

    [Fact]
    public async Task Long_diff_is_cut_at_line_end_and_available_by_path()
    {
        var diff = string.Join('\n', Enumerable.Range(0, 1_000).Select(i => $"+line {i}"));
        var pr = Sample.Pr(Sample.File("big.cs", diff), Sample.File("small.cs", "+x"));

        var all = await Run(pr, AllFiles);
        var cut = (string)all["files"]![0]!["diff"]!;
        Assert.True(cut.Length is > 5_900 and <= 6_000);
        Assert.StartsWith(cut + "\n", diff);
        Assert.True((bool)all["files"]![0]!["diff_truncated"]!);
        Assert.False((bool)all["files"]![1]!["diff_truncated"]!);
        Assert.True((bool)all["truncated"]!);

        var one = await Run(pr, """{"pr_number": 1, "path": "big.cs"}""");
        Assert.Equal(diff, (string?)one["files"]!.AsArray().Single()!["diff"]);
        Assert.False((bool)one["truncated"]!);
    }

    [Fact]
    public async Task Whole_answer_has_a_size_limit()
    {
        var diff = string.Join('\n', Enumerable.Repeat("+line", 1_000));
        var files = Enumerable.Range(0, 20).Select(i => Sample.File($"{i}.cs", diff)).ToArray();

        var result = await Run(Sample.Pr(files), AllFiles);

        Assert.Equal(20, result["files"]!.AsArray().Count);
        Assert.True(result["files"]!.AsArray().Sum(f => ((string)f!["diff"]!).Length) <= 30_000);
        Assert.True((bool)result["files"]![19]!["diff_truncated"]!);
    }

    [Fact]
    public async Task Cut_description_and_missing_files_are_reported()
    {
        var longText = string.Join('\n', Enumerable.Repeat("строка", 1_000));

        var description = await Run(Sample.Pr() with { Description = longText }, AllFiles);
        Assert.True((bool)description["description_truncated"]!);
        Assert.True((bool)description["truncated"]!);

        var files = await Run(Sample.Pr() with { HasMoreFiles = true }, AllFiles);
        Assert.False((bool)files["description_truncated"]!);
        Assert.True((bool)files["truncated"]!);
    }

    [Fact]
    public async Task Unknown_file_is_not_found()
    {
        var result = await Run(Sample.Pr(Sample.File("a.cs", "+x")), """{"pr_number": 1, "path": "b.cs"}""");

        Assert.Equal("NOT_FOUND", (string?)result["error"]);
    }
}
