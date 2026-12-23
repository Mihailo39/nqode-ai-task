using App.Claims;

namespace App.Tests;

public class PolicyEngineTests
{
    private static Claim Claim(decimal amount, int id = 1) =>
        new(id, "Test", new DateOnly(2026, 12, 1), amount, "Test claim", "doc.pdf");

    private static DocumentFacts Facts(string category, decimal total) =>
        new(category, "receipt", "Vendor", "1/2026", total, null, false, null, null, false, false, true, null, "Test document.");

    private static string Decide(decimal claimAmount, DocumentFacts facts, params int[] duplicates) =>
        PolicyEngine.Decide(Claim(claimAmount), facts, duplicates).Decision;

    [Theory]
    [InlineData(30, Decisions.Approved)]
    [InlineData(30.01, Decisions.Rejected)]
    public void Meal_Limit(double total, string expected) =>
        Assert.Equal(expected, Decide((decimal)total, Facts("meal", (decimal)total)));

    [Fact]
    public void ClientMeal_WithoutName_GoesToManualReview() =>
        Assert.Equal(Decisions.ManualReview, Decide(60, Facts("meal", 60) with { ClientMeal = true }));

    [Fact]
    public void ClientMeal_OverLimit_IsRejected() =>
        Assert.Equal(Decisions.Rejected, Decide(95, Facts("meal", 95) with { ClientMeal = true, ClientName = "Delta Ltd" }));

    [Theory]
    [InlineData(200, Decisions.Approved)]
    [InlineData(200.01, Decisions.ManualReview)]
    public void Purchase_Limit(double total, string expected) =>
        Assert.Equal(expected, Decide((decimal)total, Facts("equipment", (decimal)total)));

    [Fact]
    public void Accommodation_UsesRoomPricePerNight() =>
        Assert.Equal(Decisions.Rejected, Decide(300, Facts("accommodation", 300) with { RoomCostPerNightEur = 150 }));

    [Fact]
    public void Alcohol_IsRejected() =>
        Assert.Equal(Decisions.Rejected, Decide(22, Facts("meal", 22) with { ContainsAlcohol = true }));

    [Fact]
    public void AmountMismatch_GoesToManualReview() =>
        Assert.Equal(Decisions.ManualReview, Decide(30, Facts("transport", 10) with { TransportType = "public" }));

    [Fact]
    public void Duplicate_GoesToManualReview() =>
        Assert.Equal(Decisions.ManualReview, Decide(18, Facts("meal", 18), 23));

    [Fact]
    public void CreditNote_GoesToManualReview() =>
        Assert.Equal(Decisions.ManualReview, Decide(-20, Facts("equipment", -20) with { DocumentType = "credit_note" }));

    [Fact]
    public void UnclearPurpose_GoesToManualReview() =>
        Assert.Equal(Decisions.ManualReview, Decide(45, Facts("other", 45) with { BusinessPurposeClear = false }));
}