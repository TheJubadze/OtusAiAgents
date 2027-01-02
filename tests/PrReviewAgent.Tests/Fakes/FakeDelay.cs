using PrReviewAgent.Http;

namespace PrReviewAgent.Tests.Fakes;

/// <summary>Повтор без настоящих пауз: только записывает, сколько нужно было ждать.</summary>
class FakeDelay
{
    public List<double> Seconds { get; } = [];
    public Retry Retry => new(wait => { Seconds.Add(wait.TotalSeconds); return Task.CompletedTask; });
}
