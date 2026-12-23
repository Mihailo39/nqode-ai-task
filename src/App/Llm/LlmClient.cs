using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace App.Llm;

// Works with any OpenAI-compatible Chat Completions API (Gemini, Groq, Ollama...).
public sealed class LlmClient
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    private readonly HttpClient _http;
    private readonly LlmOptions _options;
    private readonly SemaphoreSlim _rateGate = new(1, 1);
    private readonly TimeSpan _minInterval;
    private DateTime _lastRequestUtc = DateTime.MinValue;

    public LlmClient(LlmOptions options)
    {
        _options = options;
        _minInterval = TimeSpan.FromSeconds(60.0 / Math.Max(1, options.RequestsPerMinute));
        _http = new HttpClient
        {
            BaseAddress = new Uri(options.BaseUrl.TrimEnd('/') + "/"),
            Timeout = TimeSpan.FromSeconds(options.TimeoutSeconds)
        };
        _http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", options.ApiKey);
    }

    // Returns null when every attempt failed, so the caller decides the fallback.
    public async Task<T?> CompleteJsonAsync<T>(string systemPrompt, string userPrompt, CancellationToken ct = default)
        where T : class
    {
        for (var attempt = 1; attempt <= _options.MaxAttempts; attempt++)
        {
            string? content = null;
            try
            {
                content = await CompleteAsync(systemPrompt, userPrompt, ct);
                var result = JsonSerializer.Deserialize<T>(JsonText.Extract(content), JsonOptions);
                if (result is not null) return result;
            }
            catch (Exception ex) when (ex is HttpRequestException or JsonException or TaskCanceledException)
            {
                var modelSaid = content is null ? "" : $" | model said: {Preview(content)}";
                Console.Error.WriteLine($"[LLM] attempt {attempt}/{_options.MaxAttempts} failed: {ex.Message}{modelSaid}");

                if (ex is HttpRequestException
                    {
                        StatusCode: HttpStatusCode.BadRequest or HttpStatusCode.Unauthorized
                                                 or HttpStatusCode.Forbidden or HttpStatusCode.NotFound
                    })
                    break; // permanent error (bad key, URL or model): retrying will not help

                if (attempt < _options.MaxAttempts)
                {
                    // 429 (rate limit) and 503 (busy) are temporary: wait longer before the next try.
                    var temporary = ex is HttpRequestException { StatusCode: HttpStatusCode.TooManyRequests or HttpStatusCode.ServiceUnavailable };
                    var delay = TimeSpan.FromSeconds(temporary ? 15 * attempt : 2 * attempt);
                    Console.Error.WriteLine($"[LLM] waiting {delay.TotalSeconds:0}s before retry");
                    await Task.Delay(delay, ct);
                }
            }
        }

        return null;
    }

    public async Task<string> CompleteAsync(string systemPrompt, string userPrompt, CancellationToken ct = default)
    {
        await WaitForRateLimitAsync(ct);

        var request = new Dictionary<string, object>
        {
            ["model"] = _options.Model,
            ["temperature"] = 0,
            ["messages"] = new[]
            {
                new { role = "system", content = systemPrompt },
                new { role = "user", content = userPrompt }
            }
        };
        if (_options.UseJsonMode)
            request["response_format"] = new { type = "json_object" };

        using var httpContent = new StringContent(JsonSerializer.Serialize(request), Encoding.UTF8, "application/json");
        using var response = await _http.PostAsync("chat/completions", httpContent, ct);
        var raw = await response.Content.ReadAsStringAsync(ct);

        if (!response.IsSuccessStatusCode)
            throw new HttpRequestException($"{(int)response.StatusCode}: {Preview(raw)}", null, response.StatusCode);

        ChatResponse? body;
        try
        {
            body = JsonSerializer.Deserialize<ChatResponse>(raw, JsonOptions);
        }
        catch (JsonException)
        {
            throw new JsonException($"API did not return JSON from {response.RequestMessage?.RequestUri} (status {(int)response.StatusCode}): {Preview(raw)}");
        }

        return body?.Choices.FirstOrDefault()?.Message.Content
               ?? throw new JsonException($"Response has no message content: {Preview(raw)}");
    }

    // Keeps requests under the provider's requests-per-minute limit (Gemini Flash-Lite free tier: ~15/min).
    private async Task WaitForRateLimitAsync(CancellationToken ct)
    {
        await _rateGate.WaitAsync(ct);
        try
        {
            var wait = _lastRequestUtc + _minInterval - DateTime.UtcNow;
            if (wait > TimeSpan.Zero)
                await Task.Delay(wait, ct);
            _lastRequestUtc = DateTime.UtcNow;
        }
        finally
        {
            _rateGate.Release();
        }
    }

    private static string Preview(string text) =>
        text.Length <= 300 ? text : text[..300] + "...";

    private sealed record ChatResponse(List<Choice> Choices);
    private sealed record Choice(Message Message);
    private sealed record Message(string? Content);
}
