namespace PrReviewAgent.Configuration;

/// <summary>Настройки из переменных среды. Их задаёт человек, а не модель: так она не попадёт в чужой проект.</summary>
record Settings(
    string Repository,       // PR_REPO
    string GitHubUrl,        // GITHUB_API_URL: GitHub на своём сервере
    string? GitHubToken,     // GITHUB_TOKEN: не обязателен
    string Model,            // MODEL
    string ModelUrl,         // LLM_API_URL: любой сервис с таким же форматом API
    string? ModelKey,        // OPENROUTER_API_KEY
    bool UseSop)             // SOP=off выключает инструкцию, чтобы сравнить ответы
{
    public static Settings FromEnvironment() => new(
        Read("PR_REPO") ?? "TheJubadze/eShopOnWeb",
        Read("GITHUB_API_URL") ?? "https://api.github.com",
        Read("GITHUB_TOKEN"),
        Read("MODEL") ?? "anthropic/claude-haiku-5.5",
        Read("LLM_API_URL") ?? "https://openrouter.ai/api/v1/chat/completions",
        Read("OPENROUTER_API_KEY"),
        Read("SOP") != "off");

    static string? Read(string name) =>
        Environment.GetEnvironmentVariable(name) is { Length: > 0 } value ? value : null;
}
