using System.Security.Cryptography;
using System.Text;

namespace App.Claims;

// Load claims and documents -> AI extracts facts -> code finds duplicates and applies the policy.
public sealed class ClaimPipeline(DocumentAnalyzer analyzer, string documentsDir)
{
    public async Task<List<ClaimResult>> RunAsync(IReadOnlyList<Claim> claims, CancellationToken ct = default)
    {
        var analyzed = new List<(Claim Claim, string TextHash, DocumentFacts? Facts, string? Error)>();

        // Sequential on purpose: the LLM client throttles requests to stay under the rate limit.
        foreach (var claim in claims)
        {
            Console.WriteLine($"[{analyzed.Count + 1}/{claims.Count}] claim #{claim.Id} {claim.Document}");
            try
            {
                var text = PdfText.Read(Path.Combine(documentsDir, claim.Document));
                var facts = await analyzer.AnalyzeAsync(claim, text, ct);
                analyzed.Add((claim, Hash(text), facts, facts is null ? "AI service did not return a valid answer" : null));
            }
            catch (Exception ex) // a broken or missing PDF must not stop the whole run
            {
                analyzed.Add((claim, "", null, $"document could not be read: {ex.Message}"));
            }
        }

        return analyzed.Select(a => a.Facts is null
                ? PolicyEngine.Fallback(a.Claim, a.Error!)
                : PolicyEngine.Decide(a.Claim, a.Facts, FindDuplicates(a, analyzed)))
            .OrderBy(r => r.Id)
            .ToList();
    }

    // Same document = identical text, or the same vendor and document number.
    private static List<int> FindDuplicates(
        (Claim Claim, string TextHash, DocumentFacts? Facts, string? Error) current,
        IEnumerable<(Claim Claim, string TextHash, DocumentFacts? Facts, string? Error)> all) =>
        all.Where(other => other.Claim.Id != current.Claim.Id &&
                           ((current.TextHash != "" && other.TextHash == current.TextHash) ||
                            (other.Facts is not null && current.Facts is not null && DocumentKey(other.Facts) == DocumentKey(current.Facts))))
           .Select(other => other.Claim.Id)
           .ToList();

    private static string DocumentKey(DocumentFacts f) =>
        $"{f.Vendor.Trim().ToLowerInvariant()}|{f.DocumentNumber.Trim().ToLowerInvariant()}";

    private static string Hash(string text) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text.Trim())));
}