using XiaoPengPDF.Core.Enums;
using XiaoPengPDF.Core.Models;
using XiaoPengPDF.Services;
using Xunit;

namespace XiaoPengPDF.Tests;

public class PrintServiceTests
{
    private readonly PrintService _service = new();

    [Fact]
    public void ParsePageRange_FullRange_WhenEmptyOrNull()
    {
        var result = _service.ParsePageRange("", 5);
        Assert.Equal(new[] { 1, 2, 3, 4, 5 }, result);

        var resultWhitespace = _service.ParsePageRange("   ", 3);
        Assert.Equal(new[] { 1, 2, 3 }, resultWhitespace);
    }

    [Fact]
    public void ParsePageRange_StandardRange_ParsesCorrectly()
    {
        var result = _service.ParsePageRange("1-3, 5, 7-9", 10);
        Assert.Equal(new[] { 1, 2, 3, 5, 7, 8, 9 }, result);
    }

    [Fact]
    public void ParsePageRange_ReversedAndDuplicateRanges_HandlesGracefully()
    {
        var result = _service.ParsePageRange("5-3, 4, 1-2, 5", 10);
        Assert.Equal(new[] { 1, 2, 3, 4, 5 }, result);
    }

    [Fact]
    public void ParsePageRange_ChinesePunctuation_ParsesCorrectly()
    {
        var result = _service.ParsePageRange("1，3；5-7 9", 10);
        Assert.Equal(new[] { 1, 3, 5, 6, 7, 9 }, result);
    }

    [Fact]
    public void ParsePageRange_OutOfBounds_ClampsToValidRange()
    {
        var result = _service.ParsePageRange("0-2, 8-15, 99", 10);
        Assert.Equal(new[] { 1, 2, 8, 9, 10 }, result);
    }

    [Fact]
    public void GetInstalledPrinters_ReturnsAtLeastOnePrinter()
    {
        var printers = _service.GetInstalledPrinters();
        Assert.NotEmpty(printers);
        Assert.False(string.IsNullOrWhiteSpace(printers[0].Name));

        var defaultPrinter = _service.GetDefaultPrinter();
        Assert.NotNull(defaultPrinter);
    }

    [Fact]
    public void PrintJobOptions_Defaults_AreValid()
    {
        var options = new PrintJobOptions();
        Assert.Equal(1, options.Copies);
        Assert.Equal(300, options.Dpi);
        Assert.Equal(PrintRangeMode.AllPages, options.RangeMode);
        Assert.Equal(PrintOrientation.Auto, options.Orientation);
        Assert.True(options.Collate);
    }
}
