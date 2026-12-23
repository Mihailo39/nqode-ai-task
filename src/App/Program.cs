using App.Llm;

var llm = new LlmClient(LlmOptions.FromEnvironment());

// Smoke test: `dotnet run --project src/App -- ping`
if (args.FirstOrDefault() == "ping")
{
    var pong = await llm.CompleteJsonAsync<AiDecision>(
        "You are a test endpoint. Reply only with JSON: {\"decision\":\"OK\",\"reason\":\"...\",\"confidence\":1}",
        "Ping");
    Console.WriteLine(pong is null ? "LLM NOT REACHABLE" : $"LLM OK: {pong}");
    return;
}

// TASK CODE STARTS HERE
// Pattern: 1) deterministic rules in code  2) AI only for judgement  3) validate  4) fallback
