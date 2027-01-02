using PrReviewAgent.Common;

namespace PrReviewAgent.Skills;

/// <summary>Навык: инструкция (SOP) в файле SKILL.md. Такой формат понимают и другие агенты, например Copilot.</summary>
static class Skill
{
    public const string ReviewPr = "review-pr";

    /// <summary>Возвращает текст инструкции без заголовка между строками «---».</summary>
    public static string Load(string name)
    {
        var text = EmbeddedText.Read(name);
        if (!text.StartsWith("---\n")) return text;

        var end = text.IndexOf("\n---\n", StringComparison.Ordinal);
        return end < 0 ? text : text[(end + 5)..].Trim();
    }
}
