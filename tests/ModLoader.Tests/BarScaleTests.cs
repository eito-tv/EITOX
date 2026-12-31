using ModLoader.Services.Editing;

namespace ModLoader.Tests;

public sealed class BarScaleTests
{
    [Theory]
    [InlineData(66, false, 34)] // in even numbers
    [InlineData(66, true, 33)] // with Shift, every one
    [InlineData(97, false, 50)] // it holds at the half
    [InlineData(97, true, 49)]
    [InlineData(-500, false, 0)] // the mouse can go outside
    [InlineData(900, false, 100)]
    public void ItGoesWhereTheMouseIs(double x, bool isFine, double expected) => Assert.Equal(expected, BarScale.At(x, 200, 0, 100, 1, isFine));

    [Theory]
    [InlineData(5, 100)]
    [InlineData(-100, 100)]
    [InlineData(30, 150)]
    [InlineData(1, 4)]
    public void BothEndsAreReached(double from, double to)
    {
        Assert.Equal(from, BarScale.At(0, 120, from, to, 1, false));
        Assert.Equal(to, BarScale.At(120, 120, from, to, 1, false));
        Assert.All(Enumerable.Range(0, 121), x => Assert.InRange(BarScale.At(x, 120, from, to, 1, false), from, to));
    }

    [Fact]
    public void AShortOneGoesNumberByNumberAndOneWithDecimalsKeepsThem()
    {
        Assert.Equal([0d, 1, 2, 3, 4, 5, 6], Enumerable.Range(0, 121).Select(x => BarScale.At(x, 120, 0, 6, 1, false)).Distinct());
        Assert.Equal(2.05, BarScale.At(35, 100, 1, 4, 0.05, false));
    }

    [Fact]
    public void TheStopsAreTheRoundNumbers()
    {
        Assert.Equal([0d, 25, 50, 75, 100], BarScale.StopsOf(0, 100));
        Assert.Equal([-100d, -50, 0, 50, 100], BarScale.StopsOf(-100, 100));
        Assert.Equal([50d, 100, 150], BarScale.StopsOf(30, 150));
        Assert.Equal(9, BarScale.StopsOf(-180, 180).Count);
        Assert.Empty(BarScale.StopsOf(0, 6));
    }

    [Theory]
    [InlineData("80", 80)]
    [InlineData(" 80 % ", 80)]
    [InlineData("-15", -15)]
    [InlineData("12,6", 13)]
    [InlineData("45°", 45)]
    [InlineData("", null)]
    [InlineData("-", null)]
    [InlineData("hola", null)]
    [InlineData("99999999999", null)]
    public void WhatIsWrittenIsRead(string text, int? expected) => Assert.Equal(expected, BarScale.Read(text));
}
