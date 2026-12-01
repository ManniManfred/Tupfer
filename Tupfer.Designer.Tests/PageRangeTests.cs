using Tupfer.Designer.Services;
using Xunit;

namespace Tupfer.Designer.Tests;

public class PageRangeTests
{
    [Theory]
    [InlineData("", new[] { 0, 1, 2, 3, 4 })]
    [InlineData("  ", new[] { 0, 1, 2, 3, 4 })]
    [InlineData("2", new[] { 1 })]
    [InlineData("1-3, 5", new[] { 0, 1, 2, 4 })]
    [InlineData("1 - 2; 4", new[] { 0, 1, 3 })]
    [InlineData("5 3 3 1", new[] { 0, 2, 4 })]
    [InlineData("-2", new[] { 0, 1 })]
    [InlineData("4-", new[] { 3, 4 })]
    [InlineData("2–3", new[] { 1, 2 })]
    public void Gültig(string text, int[] expected)
    {
        Assert.Equal(expected, PageRange.Parse(text, 5, out var error));
        Assert.Equal("", error);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("6")]
    [InlineData("3-7")]
    [InlineData("4-2")]
    [InlineData("a")]
    [InlineData("1-b")]
    [InlineData("-")]
    [InlineData(",")]
    public void Ungültig(string text)
    {
        Assert.Null(PageRange.Parse(text, 5, out var error));
        Assert.NotEqual("", error);
    }

    [Fact]
    public void Formatieren()
    {
        Assert.Equal("1-3,5,7-8", PageRange.Format([0, 1, 2, 4, 6, 7]));
        Assert.Equal("2", PageRange.Format([1]));
    }
}
