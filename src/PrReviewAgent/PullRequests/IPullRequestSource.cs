namespace PrReviewAgent.PullRequests;

/// <summary>Откуда брать PR. Сейчас это GitHub, позже появится Azure DevOps.</summary>
interface IPullRequestSource
{
    Task<PullRequest> GetAsync(int number);
}
