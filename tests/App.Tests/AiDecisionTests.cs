using App.Llm;

namespace App.Tests;

public class AiDecisionTests
{
    private static readonly string[] Allowed = ["APPROVE", "REJECT", "ESCALATE"];

    [Theory]
    [InlineData("APPROVE", "ok", 0.9, true)]
    [InlineData("approve", "ok", 0.9, true)]
    [InlineData("MAYBE", "ok", 0.9, false)]
    [InlineData("REJECT", "", 0.9, false)]
    [InlineData("REJECT", "ok", 1.5, false)]
    public void IsValid_ChecksDecisionReasonAndConfidence(string decision, string reason, double confidence, bool expected) =>
        Assert.Equal(expected, new AiDecision(decision, reason, confidence).IsValid(Allowed));

    [Fact]
    public void Extract_RemovesCodeFences() =>
        Assert.Equal("{\"a\":1}", JsonText.Extract("```json\n{\"a\":1}\n```"));
}
