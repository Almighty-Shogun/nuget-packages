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
        Assert.Equal(expected, new ImageDimensionConstraints(20, 30).MatchesExact(Size(width, height)));
    }

    [Theory]
    [InlineData(20, 30, true)]
    [InlineData(21, 31, true)]
    [InlineData(19, 300, false)]
    [InlineData(200, 29, false)]
    public void MatchesMinimum_WhenComparingBothSides_RequiresEachToBeAtLeastTheLimit(int width, int height, bool expected)
    {
        Assert.Equal(expected, new ImageDimensionConstraints(20, 30).MatchesMinimum(Size(width, height)));
    }

    [Theory]
    [InlineData(20, 30, true)]
    [InlineData(1, 1, true)]
    [InlineData(21, 1, false)]
    [InlineData(1, 31, false)]
    public void MatchesMaximum_WhenComparingBothSides_RequiresEachToBeAtMostTheLimit(int width, int height, bool expected)
    {
        Assert.Equal(expected, new ImageDimensionConstraints(20, 30).MatchesMaximum(Size(width, height)));
    }

    [Theory]
    [InlineData(10, 30, 20, 30)]
    [InlineData(20, 20, 20, 30)]
    [InlineData(20, 30, 21, 30)]
    [InlineData(20, 30, 20, 31)]
    public void MatchesExact_WhenTheImagesHaveDifferentSizes_ReturnsFalse(int minWidth, int minHeight, int maxWidth, int maxHeight)
    {
        var dimensions = new ImageDimensionRange(minWidth, minHeight, maxWidth, maxHeight);

        Assert.False(new ImageDimensionConstraints(20, 30).MatchesExact(dimensions));
    }

    [Theory]
    [InlineData(19, 30, false)]
    [InlineData(20, 29, false)]
    [InlineData(20, 30, true)]
    public void MatchesMinimum_WhenTheImagesHaveDifferentSizes_ComparesTheSmallest(int minWidth, int minHeight, bool expected)
    {
        var dimensions = new ImageDimensionRange(minWidth, minHeight, 500, 500);

        Assert.Equal(expected, new ImageDimensionConstraints(20, 30).MatchesMinimum(dimensions));
    }

    [Theory]
    [InlineData(21, 30, false)]
    [InlineData(20, 31, false)]
    [InlineData(20, 30, true)]
    public void MatchesMaximum_WhenTheImagesHaveDifferentSizes_ComparesTheLargest(int maxWidth, int maxHeight, bool expected)
    {
        var dimensions = new ImageDimensionRange(1, 1, maxWidth, maxHeight);

        Assert.Equal(expected, new ImageDimensionConstraints(20, 30).MatchesMaximum(dimensions));
    }

    private static ImageDimensionRange Size(int width, int height) => new(width, height, width, height);
}
