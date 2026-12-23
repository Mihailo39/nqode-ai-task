namespace App.Llm;

public sealed record LlmOptions(
    string ApiKey,
    string BaseUrl,
    string Model,
    bool UseJsonMode = true,
    int MaxAttempts = 5,
    int TimeoutSeconds = 60,
    int RequestsPerMinute = 12)
{
    public static LlmOptions FromEnvironment() => new(
        ApiKey: Environment.GetEnvironmentVariable("LLM_API_KEY")?.Trim()
                ?? throw new InvalidOperationException("Set the LLM_API_KEY environment variable."),
        BaseUrl: Environment.GetEnvironmentVariable("LLM_BASE_URL") ?? "https://generativelanguage.googleapis.com/v1beta/openai/",
        Model: Environment.GetEnvironmentVariable("LLM_MODEL") ?? "gemini-flash-lite-latest",
        UseJsonMode: Environment.GetEnvironmentVariable("LLM_JSON_MODE") != "false",
        RequestsPerMinute: int.TryParse(Environment.GetEnvironmentVariable("LLM_RPM"), out var rpm) ? rpm : 12);
}
