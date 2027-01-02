using PrReviewAgent.PullRequests;

namespace PrReviewAgent.Tests.Fakes;

static class Sample
{
    public static PullRequest Pr(params ChangedFile[] files) =>
        new(1, "Заголовок", "Описание", "abc", files.Length, false, files);

    public static ChangedFile File(string path, string? diff) => new(path, "modified", 1, 0, diff);
}
