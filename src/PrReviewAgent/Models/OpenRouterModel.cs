using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using PrReviewAgent.Http;

namespace PrReviewAgent.Models;

class OpenRouterModel : IChatModel
{
    const int MaxAnswerTokens = 8_000;

    readonly HttpClient http;
    readonly string url;
    readonly string model;
    readonly Retry retry;

    public OpenRouterModel(string url, string apiKey, string model, Retry retry, HttpMessageHandler? handler = null)
    {
        this.url = url;
        this.model = model;
        this.retry = retry;

        http = new HttpClient(handler ?? new HttpClientHandler()) { Timeout = TimeSpan.FromMinutes(2) };
        http.DefaultRequestHeaders.Add("Authorization", $"Bearer {apiKey}");
    }

    public async Task<JsonObject> AskAsync(JsonArray messages, string toolSchema)
    {
        var request = new JsonObject
        {
            ["model"] = model,
            ["max_tokens"] = MaxAnswerTokens,
            ["messages"] = messages.DeepClone(),
            ["tools"] = new JsonArray(new JsonObject
            {
                ["type"] = "function",
                ["function"] = JsonNode.Parse(toolSchema)
            })
        };

        JsonObject? body;
        try
        {
            using var response = await retry.SendAsync("Модель",
                () => http.PostAsync(url, new StringContent(request.ToJsonString(), Encoding.UTF8, "application/json")),
                retryOn: status => status == HttpStatusCode.TooManyRequests || Retry.IsServerError(status));

            if (!response.IsSuccessStatusCode) throw ToError((int)response.StatusCode);
            body = JsonNode.Parse(await response.Content.ReadAsStringAsync()) as JsonObject;
        }
        catch (TaskCanceledException)
        {
            throw new ModelException("не дождались ответа за 2 минуты.");
        }
        catch (HttpRequestException)
        {
            throw new ModelException("нет связи с сервисом. Проверьте интернет.");
        }
        catch (JsonException)
        {
            throw new ModelException("сервис прислал непонятный ответ.");
        }

        // OpenRouter может прислать ошибку и с кодом 200.
        if (body?["error"] is { } error)
            throw ToError((error as JsonObject)?["code"] is JsonValue code && code.TryGetValue<int>(out var number) ? number : 0);

        var usage = body?["usage"] as JsonObject;
        Console.Error.WriteLine($"[токены: {usage?["prompt_tokens"]} + {usage?["completion_tokens"]}, цена: ${usage?["cost"]}]");

        var choice = (body?["choices"] as JsonArray)?.FirstOrDefault() as JsonObject;
        var message = choice?["message"]?.DeepClone() as JsonObject
            ?? throw new ModelException("в ответе нет сообщения.");

        // Ответ упёрся в лимит: честно сообщаем, иначе последние замечания пропадут незаметно.
        if ((string?)choice?["finish_reason"] == "length")
            message["content"] = (string?)message["content"] + "\n\n[Ответ обрезан: достигнут лимит длины.]";

        return message;
    }

    static ModelException ToError(int code) => new(code switch
    {
        400 or 404 => $"запрос отклонён (код {code}). Проверьте имя модели в переменной MODEL.",
        401 => "ключ не подошёл (код 401). Проверьте OPENROUTER_API_KEY.",
        402 => "закончились средства или лимит ключа (код 402).",
        403 => "доступ запрещён (код 403).",
        429 => "слишком много запросов (код 429). Подождите и попробуйте снова.",
        >= 500 => $"сбой на стороне сервиса (код {code}). Попробуйте позже.",
        _ => $"неизвестная ошибка (код {code})."
    });
}
