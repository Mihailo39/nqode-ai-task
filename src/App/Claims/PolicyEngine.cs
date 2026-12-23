using System.Globalization;

namespace App.Claims;

// Deterministic part: applies the expense policy to the facts from the AI. Same input -> same decision, unit-testable.
public static class PolicyEngine
{
    public const decimal MealLimit = 30m;
    public const decimal ClientMealLimit = 80m;
    public const decimal AccommodationPerNightLimit = 120m;
    public const decimal PurchaseApprovalLimit = 200m;

    public static ClaimResult Decide(Claim claim, DocumentFacts f, IReadOnlyList<int> duplicateClaimIds)
    {
        (string Decision, string Reason) result = Evaluate(claim, f, duplicateClaimIds);
        return new ClaimResult(claim.Id, f.Category, f.TotalEur, result.Decision, $"{f.Summary.TrimEnd('.')}. {result.Reason}");
    }

    // Used when the AI could not analyze the document.
    public static ClaimResult Fallback(Claim claim, string reason) =>
        new(claim.Id, "other", claim.AmountEur, Decisions.ManualReview,
            $"Automatic analysis failed ({reason}). Reviewer should check the document manually against the claim.");

    private static (string, string) Evaluate(Claim claim, DocumentFacts f, IReadOnlyList<int> duplicates)
    {
        // Rule 10: credit notes
        if (f.DocumentType == "credit_note" || f.TotalEur < 0 || claim.AmountEur < 0)
            return (Decisions.ManualReview,
                $"Credit note of {Eur(f.TotalEur)} (rule 10). Check which original purchase it refunds and offset it against that claim.");

        // Rule 9: duplicates
        if (duplicates.Count > 0)
            return (Decisions.ManualReview,
                $"The same document ({f.Vendor}, no. {f.DocumentNumber}) is also submitted in claim #{string.Join(", #", duplicates)} (rule 9). Check which claim is valid and reject the other.");

        // Rule 8: claim amount must match the document
        if (Math.Abs(claim.AmountEur - f.TotalEur) > 0.01m)
            return (Decisions.ManualReview,
                $"The claim says {Eur(claim.AmountEur)} but the document total is {Eur(f.TotalEur)} (rule 8). Check the correct amount with the employee.");

        // Rules 5 and 6
        if (f.PersonalExpense)
            return (Decisions.Rejected, "Personal expenses are not reimbursed (rule 6).");
        if (f.ContainsAlcohol)
            return (Decisions.Rejected, "The document contains alcohol, which is not reimbursed (rule 5).");

        // Description does not match the document
        if (!string.IsNullOrWhiteSpace(f.ConsistencyIssue))
            return (Decisions.ManualReview, $"Check with the employee: {f.ConsistencyIssue.TrimEnd('.')}.");

        // Rule 7
        if (!f.BusinessPurposeClear)
            return (Decisions.ManualReview,
                "The business purpose is not clear (rule 7). Ask the employee what the expense was for and what was bought.");

        return f.Category switch
        {
            "meal" => Meal(f),
            "transport" => Transport(f),
            "accommodation" => Accommodation(f),
            "equipment" or "software" or "services" => Purchase(f),
            _ => (Decisions.ManualReview, "The policy has no rule for this kind of expense. Check whether it is a valid business cost.")
        };
    }

    // Rule 1
    private static (string, string) Meal(DocumentFacts f)
    {
        if (!f.ClientMeal)
            return f.TotalEur <= MealLimit
                ? (Decisions.Approved, $"Meal within the {Eur(MealLimit)} limit (rule 1).")
                : (Decisions.Rejected, $"Meal of {Eur(f.TotalEur)} is over the {Eur(MealLimit)} limit (rule 1).");

        if (string.IsNullOrWhiteSpace(f.ClientName))
            return (Decisions.ManualReview, "Meal with a client, but the client's name is not stated (rule 1). Ask the employee for the client's name.");

        return f.TotalEur <= ClientMealLimit
            ? (Decisions.Approved, $"Meal with client {f.ClientName} within the {Eur(ClientMealLimit)} limit (rule 1).")
            : (Decisions.Rejected, $"Meal with client {f.ClientName} of {Eur(f.TotalEur)} is over the {Eur(ClientMealLimit)} limit (rule 1).");
    }

    // Rule 2 (business purpose of the taxi is already checked by rule 7 and the consistency check above)
    private static (string, string) Transport(DocumentFacts f) => f.TransportType switch
    {
        "public" => (Decisions.Approved, "Public transport is always approved (rule 2)."),
        "taxi" => (Decisions.Approved, "Taxi for a business purpose (rule 2)."),
        _ => (Decisions.ManualReview, "Transport that is neither public transport nor taxi. Check whether it is allowed.")
    };

    // Rule 3
    private static (string, string) Accommodation(DocumentFacts f)
    {
        var perNight = f.RoomCostPerNightEur ?? f.TotalEur;
        return perNight <= AccommodationPerNightLimit
            ? (Decisions.Approved, $"Room costs {Eur(perNight)} per night, within the {Eur(AccommodationPerNightLimit)} limit (rule 3).")
            : (Decisions.Rejected, $"Room costs {Eur(perNight)} per night, over the {Eur(AccommodationPerNightLimit)} limit (rule 3).");
    }

    // Rule 4
    private static (string, string) Purchase(DocumentFacts f) =>
        f.TotalEur <= PurchaseApprovalLimit
            ? (Decisions.Approved, $"{Cap(f.Category)} up to {Eur(PurchaseApprovalLimit)} is approved (rule 4).")
            : (Decisions.ManualReview, $"{Cap(f.Category)} over {Eur(PurchaseApprovalLimit)} (rule 4). A manager should confirm the purchase is needed.");

    private static string Eur(decimal amount) => $"{amount.ToString("0.00", CultureInfo.InvariantCulture)} EUR";
    private static string Cap(string s) => char.ToUpperInvariant(s[0]) + s[1..];
}