using System.Net;

namespace PrReviewAgent.Http;

/// <summary>Повтор запроса при временном сбое.</summary>
/// <param name="delay">Как ждать между попытками. Тесты подставляют своё, чтобы не ждать по-настоящему.</param>
class Retry(Func<TimeSpan, Task>? delay = null)
{
    const int MaxAttempts = 3;
    static readonly TimeSpan MaxWait = TimeSpan.FromSeconds(20);

    readonly Func<TimeSpan, Task> delay = delay ?? Task.Delay;

    public static bool IsServerError(HttpStatusCode status) => status >= HttpStatusCode.InternalServerError;

    // Повторяются только запросы без побочных эффектов: чтение PR и вопрос к модели.
    // Превышение времени ожидания не повторяется: иначе пользователь ждал бы втрое дольше.
    public async Task<HttpResponseMessage> SendAsync(string service,
        Func<Task<HttpResponseMessage>> send, Func<HttpStatusCode, bool> retryOn)
    {
        for (var attempt = 1; ; attempt++)
        {
            var wait = TimeSpan.FromSeconds(attempt == 1 ? 1 : 3);
            string reason;
            try
            {
                var response = await send();
                if (attempt == MaxAttempts || !retryOn(response.StatusCode)) return response;

                // Сервис сам сказал, сколько ждать. Если слишком долго, сразу сообщаем об ошибке.
                if (response.Headers.RetryAfter?.Delta is { } asked) wait = asked;
                if (wait > MaxWait) return response;

                reason = $"код {(int)response.StatusCode}";
                response.Dispose();
            }
            catch (HttpRequestException) when (attempt < MaxAttempts)
            {
                reason = "нет связи";
            }

            Console.Error.WriteLine($"[{service}: {reason}, повтор через {wait.TotalSeconds:0} с]");
            await delay(wait);
        }
    }
}
