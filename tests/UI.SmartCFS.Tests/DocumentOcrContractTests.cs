using System.Text.Json.Nodes;
using UI.SmartCFS.API.Controllers;
using Xunit;

namespace UI.SmartCFS.Tests;

public sealed class DocumentOcrContractTests
{
    [Fact]
    public void ReviewedContainerNumbersRemainAnArrayForReconciliation()
    {
        var normalized = OcrReviewFieldNormalizer.Normalize(
            "containerNumbers", "MSCU1234567, TGHU7654321; mscu1234567\\n") as JsonArray;

        Assert.NotNull(normalized);
        Assert.Equal(new[] { "MSCU1234567", "TGHU7654321" },
            normalized.Select(item => item!.GetValue<string>()).ToArray());
    }

    [Fact]
    public void ReviewedScalarFieldsRemainStrings()
    {
        var normalized = OcrReviewFieldNormalizer.Normalize("billOfLadingNumber", "BL-001");

        Assert.Equal("BL-001", normalized!.GetValue<string>());
    }

    [Fact]
    public void EmptyReviewedContainerListRemainsAnEmptyArray()
    {
        var normalized = OcrReviewFieldNormalizer.Normalize("containerNumbers", " ") as JsonArray;

        Assert.NotNull(normalized);
        Assert.Empty(normalized);
    }
}
