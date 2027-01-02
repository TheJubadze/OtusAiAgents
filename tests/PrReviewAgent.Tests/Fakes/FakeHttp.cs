using System.Net;
using System.Text;

namespace PrReviewAgent.Tests.Fakes;

/// <summary>Вместо сети: отдаёт заготовленные ответы по очереди, последний повторяет.</summary>
class FakeHttp(params Func<HttpResponseMessage>[] answers) : HttpMessageHandler
{
    public int Requests { get; private set; }
    public List<string> Bodies { get; } = [];

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancel)
    {
        if (request.Content is not null) Bodies.Add(await request.Content.ReadAsStringAsync(cancel));
        return answers[Math.Min(Requests++, answers.Length - 1)]();
    }

    public static Func<HttpResponseMessage> Json(string body) => () =>
        new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    public static Func<HttpResponseMessage> Error(int code, string? header = null, string? value = null) => () =>
    {
        var response = new HttpResponseMessage((HttpStatusCode)code) { Content = new StringContent("{}") };
        if (header is not null) response.Headers.Add(header, value);
        return response;
    };

    public static Func<HttpResponseMessage> NoConnection => () => throw new HttpRequestException();
    public static Func<HttpResponseMessage> TimedOut => () => throw new TaskCanceledException();
}
