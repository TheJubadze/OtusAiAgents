using PrReviewAgent.PullRequests;

namespace PrReviewAgent.Tests.Fakes;

class FakeSource(PullRequest pr) : IPullRequestSource
{
    public int Calls { get; private set; }
    public Task<PullRequest> GetAsync(int number) { Calls++; return Task.FromResult(pr with { Number = number }); }
}
