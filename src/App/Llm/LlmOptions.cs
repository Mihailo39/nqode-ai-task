namespace App.Llm;

public sealed record LlmOptions(
    string ApiKey,
    string BaseUrl,
    string Model,
    bool UseJsonMode = true,
    int MaxAttempts = 3,
    int TimeoutSeconds = 30)
{
    public static LlmOptions FromEnvironment() => new(
        ApiKey: Environment.GetEnvironmentVariable("LLM_API_KEY")
                ?? throw new InvalidOperationException("Set the LLM_API_KEY environment variable."),
        BaseUrl: Environment.GetEnvironmentVariable("LLM_BASE_URL") ?? "https://api.groq.com/openai/v1/",
        Model: Environment.GetEnvironmentVariable("LLM_MODEL") ?? "llama-3.3-70b-versatile",
        UseJsonMode: Environment.GetEnvironmentVariable("LLM_JSON_MODE") != "false");
}
