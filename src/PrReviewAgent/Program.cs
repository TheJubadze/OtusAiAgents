using System.Text;
using PrReviewAgent.Agents;
using PrReviewAgent.Common;
using PrReviewAgent.Configuration;
using PrReviewAgent.Http;
using PrReviewAgent.Models;
using PrReviewAgent.PullRequests.GitHub;
using PrReviewAgent.Skills;
using PrReviewAgent.Tools.GetPrChanges;

// Агент:             dotnet run --project src/PrReviewAgent -- "Посмотри PR 1"
// Только инструмент: dotnet run --project src/PrReviewAgent -- --tool '{"pr_number": 1, "path": null}'

Console.OutputEncoding = Encoding.UTF8;

var settings = Settings.FromEnvironment();
var retry = new Retry();
var source = new GitHubSource(settings.GitHubUrl, settings.GitHubToken, settings.Repository, retry);
var tool = new GetPrChangesTool(source);

if (args is ["--tool", var toolArguments])
{
    var result = await tool.ExecuteAsync(toolArguments);
    Console.WriteLine(result.ToJsonString(Json.Readable));
    return 0;
}

if (args is not [var question] || question.StartsWith("--"))
{
    Console.Error.WriteLine("Использование: dotnet run --project src/PrReviewAgent -- \"Посмотри PR 1\"");
    return 1;
}

if (settings.ModelKey is null)
{
    Console.Error.WriteLine("Не задана переменная среды OPENROUTER_API_KEY.");
    return 1;
}

try
{
    var model = new OpenRouterModel(settings.ModelUrl, settings.ModelKey, settings.Model, retry);
    var agent = new Agent(model, tool, settings.UseSop ? Skill.Load(Skill.ReviewPr) : null);
    Console.WriteLine(await agent.RunAsync(question));
    return 0;
}
catch (ModelException e)
{
    Console.Error.WriteLine($"Модель недоступна: {e.Message}");
    return 1;
}
