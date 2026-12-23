namespace App.Claims;

// One row from claims.csv.
public sealed record Claim(int Id, string Employee, DateOnly SubmittedDate, decimal AmountEur, string Description, string Document);

// Facts the AI reads from the document. The AI does not make the final decision; the policy engine does.
public sealed record DocumentFacts(
    string Category,
    string DocumentType,
    string Vendor,
    string DocumentNumber,
    decimal TotalEur,
    decimal? RoomCostPerNightEur,
    bool ClientMeal,
    string? ClientName,
    string? TransportType,
    bool ContainsAlcohol,
    bool PersonalExpense,
    bool BusinessPurposeClear,
    string? ConsistencyIssue,
    string Summary)
{
    public static readonly string[] Categories = ["meal", "transport", "accommodation", "equipment", "software", "services", "other"];
    public static readonly string[] DocumentTypes = ["receipt", "invoice", "credit_note"];
    public static readonly string[] TransportTypes = ["public", "taxi", "other"];

    // Returns a description of the problem (sent back to the model as a hint), or null when valid.
    public string? Validate()
    {
        if (!Categories.Contains(Category))
            return $"\"category\" must be one of {string.Join(", ", Categories)}, but was \"{Category}\".";
        if (!DocumentTypes.Contains(DocumentType))
            return $"\"documentType\" must be one of {string.Join(", ", DocumentTypes)}, but was \"{DocumentType}\".";
        if (Category == "transport" && !TransportTypes.Contains(TransportType))
            return $"\"transportType\" must be one of {string.Join(", ", TransportTypes)} for transport documents.";
        if (Category == "accommodation" && RoomCostPerNightEur is null or <= 0)
            return "\"roomCostPerNightEur\" must be a positive number for accommodation documents.";
        if (string.IsNullOrWhiteSpace(Summary))
            return "\"summary\" must not be empty.";
        return null;
    }
}

public static class Decisions
{
    public const string Approved = "APPROVED";
    public const string Rejected = "REJECTED";
    public const string ManualReview = "MANUAL_REVIEW";
}

// One row in results.csv.
public sealed record ClaimResult(int Id, string Category, decimal AmountEur, string Decision, string Reasoning);
