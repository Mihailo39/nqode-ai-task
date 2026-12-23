using App.Claims;
using App.Llm;

var llm = new LlmClient(LlmOptions.FromEnvironment());

// Smoke test: `dotnet run --project src/App -- ping`
if (args.FirstOrDefault() == "ping")
{
    var pong = await llm.CompleteJsonAsync<AiDecision>(
        """
        You are a health-check endpoint. Respond ONLY with a JSON object, no other text, exactly in this shape:
        {"decision": "OK", "reason": "<one short sentence>", "confidence": 1}
        """,
        "Health check request. Return the JSON object now.");
    Console.WriteLine(pong is null ? "LLM NOT REACHABLE" : $"LLM OK: {pong}");
    return;
}

// Usage: dotnet run --project src/App -- [claims.csv] [documents dir] [results.csv]
var claimsPath = args.ElementAtOrDefault(0) ?? "claims.csv";
var documentsDir = args.ElementAtOrDefault(1) ?? "documents";
var resultsPath = args.ElementAtOrDefault(2) ?? "results.csv";

var claims = ClaimsCsv.Read(claimsPath);
var policy = File.ReadAllText("policy.md");
var pipeline = new ClaimPipeline(new DocumentAnalyzer(llm, policy), documentsDir);

var results = await pipeline.RunAsync(claims);
ClaimsCsv.WriteResults(resultsPath, results);

Console.WriteLine();
foreach (var r in results)
    Console.WriteLine($"#{r.Id,-3} {r.Category,-13} {r.AmountEur,8:0.00}  {r.Decision,-13} {r.Reasoning}");
Console.WriteLine();
Console.WriteLine($"Total: {results.Count} | " +
                  string.Join(" | ", results.GroupBy(r => r.Decision).Select(g => $"{g.Key}: {g.Count()}")));
Console.WriteLine($"Saved to {resultsPath}");