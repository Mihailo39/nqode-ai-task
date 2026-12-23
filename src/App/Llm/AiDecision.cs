namespace App.Llm;

// Generic shape for "AI makes a decision". Rename or extend fields to match the task.
public sealed record AiDecision(string Decision, string Reason, double Confidence)
{
    public bool IsValid(IReadOnlyCollection<string> allowedDecisions) =>
        allowedDecisions.Contains(Decision, StringComparer.OrdinalIgnoreCase)
        && !string.IsNullOrWhiteSpace(Reason)
        && Confidence is >= 0 and <= 1;
}
