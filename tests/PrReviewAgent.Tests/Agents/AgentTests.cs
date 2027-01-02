using PrReviewAgent.Agents;
using PrReviewAgent.Skills;
using PrReviewAgent.Tests.Fakes;
using PrReviewAgent.Tools.GetPrChanges;
using static PrReviewAgent.Tests.Fakes.FakeModel;

namespace PrReviewAgent.Tests.Agents;

public class AgentTests
{
    const string AllFiles = """{"pr_number": 1, "path": null}""";

    readonly FakeSource source = new(Sample.Pr(Sample.File("a.cs", "+x")));

    Agent Create(FakeModel model, string? sop = null) => new(model, new GetPrChangesTool(source), sop);

    [Fact]
    public async Task Calls_the_tool_and_returns_the_answer()
    {
        var model = new FakeModel(step => step == 1 ? Call(AllFiles) : Say("Ревью"));

        Assert.Equal("Ревью", await Create(model).RunAsync("Посмотри PR 1"));
        Assert.Equal("OK", (string?)model.LastToolResult["status"]);
        Assert.Equal(1, source.Calls);
    }

    [Fact]
    public async Task Answers_without_the_tool_when_it_is_not_needed()
    {
        Assert.Equal("Привет", await Create(new FakeModel(_ => Say("Привет"))).RunAsync("Привет"));
        Assert.Equal(0, source.Calls);
    }

    [Fact]
    public async Task Repeated_call_is_not_executed()
    {
        var model = new FakeModel(_ => Call(AllFiles));

        Assert.StartsWith("Остановлено", await Create(model).RunAsync("Посмотри PR 1"));
        Assert.Equal(1, source.Calls);
        Assert.Equal("REPEATED_CALL", (string?)model.LastToolResult["error"]);
    }

    [Fact]
    public async Task Stops_after_six_steps()
    {
        var model = new FakeModel(step => Call($$"""{"pr_number": {{step}}, "path": null}"""));

        Assert.StartsWith("Остановлено", await Create(model).RunAsync("Посмотри все PR"));
        Assert.Equal(6, model.Calls);
    }

    [Fact]
    public async Task Model_learns_about_its_mistakes()
    {
        var wrongArguments = new FakeModel(step => step == 1 ? Call("""{"pr_number": "one"}""") : Say("Понял"));
        await Create(wrongArguments).RunAsync("Посмотри PR");
        Assert.Equal("VALIDATION", (string?)wrongArguments.LastToolResult["error"]);

        var wrongTool = new FakeModel(step => step == 1 ? Call("{}", "delete_repo") : Say("Понял"));
        await Create(wrongTool).RunAsync("Посмотри PR");
        Assert.Equal("UNKNOWN_TOOL", (string?)wrongTool.LastToolResult["error"]);

        Assert.Equal(0, source.Calls);
    }

    [Fact]
    public async Task Sop_is_sent_without_the_file_header()
    {
        var sop = Skill.Load(Skill.ReviewPr);
        var model = new FakeModel(_ => Say("Ок"));

        await Create(model, sop).RunAsync("Посмотри PR 1");

        Assert.StartsWith("# SOP", sop);
        Assert.EndsWith(sop, (string?)model.Messages[0]!["content"]);
    }
}
