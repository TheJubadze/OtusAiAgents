using System.Net;
using System.Text.Json.Nodes;
using PrReviewAgent.Http;
using PrReviewAgent.Tools;

namespace PrReviewAgent.PullRequests.GitHub;

class GitHubSource : IPullRequestSource
{
    const int PageSize = 100;            // максимум GitHub за один запрос

    const string TransientHint = "Не вызывай инструмент снова. Сообщи пользователю и предложи попробовать позже.";

    readonly HttpClient http;
    readonly string repository;
    readonly Retry retry;

    public GitHubSource(string apiUrl, string? token, string repository, Retry retry, HttpMessageHandler? handler = null)
    {
        this.repository = repository;
        this.retry = retry;

        http = new HttpClient(handler ?? new HttpClientHandler())
        {
            BaseAddress = new Uri($"{apiUrl}/repos/{repository}/"),
            Timeout = TimeSpan.FromSeconds(15)
        };
        http.DefaultRequestHeaders.Add("User-Agent", "pr-review-agent");
        http.DefaultRequestHeaders.Add("Accept", "application/vnd.github+json");

        // Для публичных PR токен не нужен, с ним только выше лимит запросов.
        if (!string.IsNullOrEmpty(token))
            http.DefaultRequestHeaders.Add("Authorization", $"Bearer {token}");
    }

    public async Task<PullRequest> GetAsync(int number)
    {
        var pr = await GetJsonAsync($"pulls/{number}", number);
        var files = (await GetJsonAsync($"pulls/{number}/files?per_page={PageSize}", number)).AsArray();
        var total = (int)pr["changed_files"]!;

        return new PullRequest(
            number,
            (string)pr["title"]!,
            (string?)pr["body"] ?? "",
            (string)pr["head"]!["sha"]!,
            total,
            total > files.Count,
            files.Select(f => new ChangedFile(
                (string)f!["filename"]!,
                (string)f["status"]!,
                (int)f["additions"]!,
                (int)f["deletions"]!,
                (string?)f["patch"])).ToList());
    }

    async Task<JsonNode> GetJsonAsync(string url, int number)
    {
        try
        {
            using var response = await retry.SendAsync("GitHub", () => http.GetAsync(url), Retry.IsServerError);
            if (!response.IsSuccessStatusCode) throw ToError(response, number);
            return JsonNode.Parse(await response.Content.ReadAsStringAsync())!;
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
        {
            throw new ToolException("TRANSIENT", "GitHub не ответил.", TransientHint);
        }
    }

    ToolException ToError(HttpResponseMessage response, int number)
    {
        var limitReached = response.StatusCode == HttpStatusCode.TooManyRequests
            || response.StatusCode == HttpStatusCode.Forbidden
            && (response.Headers.Contains("Retry-After")
                || response.Headers.TryGetValues("X-RateLimit-Remaining", out var left) && left.First() == "0");

        if (limitReached)
            return new("RATE_LIMITED", "Исчерпан лимит запросов к GitHub.",
                "Не повторяй вызов. Сообщи пользователю, что нужно подождать или задать GITHUB_TOKEN.");

        return response.StatusCode switch
        {
            HttpStatusCode.NotFound => new("NOT_FOUND", $"PR {number} не найден в репозитории {repository}.",
                "Не подбирай другие номера. Попроси пользователя проверить номер PR."),
            HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => new("PERMISSION", "Нет доступа к репозиторию.",
                "Не повторяй вызов. Сообщи пользователю о проблеме с доступом."),
            >= HttpStatusCode.InternalServerError => new("TRANSIENT", $"Ошибка на стороне GitHub: {(int)response.StatusCode}.",
                TransientHint),
            _ => new("UNEXPECTED", $"Неожиданный ответ GitHub: {(int)response.StatusCode}.",
                "Не повторяй вызов. Сообщи пользователю код ответа.")
        };
    }
}
