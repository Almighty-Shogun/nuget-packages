namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class ImageDimensionConstraintsTests
{
    [Theory]
    [InlineData(20, 30, true)]
    [InlineData(30, 20, false)]
    [InlineData(21, 30, false)]
    [InlineData(20, 29, false)]
    public void MatchesExact_WhenComparingBothSides_RequiresEqualWidthAndHeight(int width, int height, bool expected)
    {
        Assert.Equal(expected, new ImageDimensionConstraints(20, 30).MatchesExact(new ImageDimensions(width, height)));
    }

    [Theory]
    [InlineData(20, 30, true)]
    [InlineData(21, 31, true)]
    [InlineData(19, 300, false)]
    [InlineData(200, 29, false)]
    public void MatchesMinimum_WhenComparingBothSides_RequiresEachToBeAtLeastTheLimit(int width, int height, bool expected)
    {
        Assert.Equal(expected, new ImageDimensionConstraints(20, 30).MatchesMinimum(new ImageDimensions(width, height)));
    }

    [Theory]
    [InlineData(20, 30, true)]
    [InlineData(1, 1, true)]
    [InlineData(21, 1, false)]
    [InlineData(1, 31, false)]
    public void MatchesMaximum_WhenComparingBothSides_RequiresEachToBeAtMostTheLimit(int width, int height, bool expected)
    {
        Assert.Equal(expected, new ImageDimensionConstraints(20, 30).MatchesMaximum(new ImageDimensions(width, height)));
    }
}
