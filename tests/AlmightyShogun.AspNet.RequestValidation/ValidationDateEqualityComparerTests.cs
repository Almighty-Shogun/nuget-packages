namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class ValidationDateEqualityComparerTests
{
    [Fact]
    public void Equals_WhenDateTimesAreTheSameUtcInstant_ReturnsTrue()
    {
        DateTime utc = new(2026, 7, 20, 10, 0, 0, DateTimeKind.Utc);
        DateTime local = utc.ToLocalTime();
        DateTime unspecified = DateTime.SpecifyKind(utc, DateTimeKind.Unspecified);

        Assert.True(ValidationDateEqualityComparer.Instance.Equals(local, utc));
        Assert.True(ValidationDateEqualityComparer.Instance.Equals(unspecified, utc));
        Assert.Equal(ValidationDateEqualityComparer.Instance.GetHashCode(local), ValidationDateEqualityComparer.Instance.GetHashCode(utc));
    }

    [Fact]
    public void Equals_WhenDateTimesAreDifferentInstants_ReturnsFalse()
    {
        DateTime utc = new(2026, 7, 20, 10, 0, 0, DateTimeKind.Utc);

        Assert.False(ValidationDateEqualityComparer.Instance.Equals(utc, utc.AddTicks(1)));
    }

    [Fact]
    public void Equals_WhenNullableDateTimesAreCompared_TreatsNullAsOnlyEqualToNull()
    {
        DateTime? utc = new DateTime(2026, 7, 20, 10, 0, 0, DateTimeKind.Utc);
        DateTime? unspecified = DateTime.SpecifyKind(utc.Value, DateTimeKind.Unspecified);

        Assert.True(ValidationDateEqualityComparer.Instance.Equals(unspecified, utc));
        Assert.True(ValidationDateEqualityComparer.Instance.Equals((DateTime?)null, null));
        Assert.False(ValidationDateEqualityComparer.Instance.Equals(utc, null));
        Assert.Equal(0, ValidationDateEqualityComparer.Instance.GetHashCode((DateTime?)null));
    }

    [Fact]
    public void For_WhenTypeIsADateTime_ReturnsTheUtcComparer()
    {
        Assert.Same(ValidationDateEqualityComparer.Instance, ValidationDateEqualityComparer.For<DateTime>());
        Assert.Same(ValidationDateEqualityComparer.Instance, ValidationDateEqualityComparer.For<DateTime?>());
    }

    [Fact]
    public void For_WhenTypeIsNotADateTime_ReturnsTheDefaultComparer()
    {
        Assert.Same(EqualityComparer<string>.Default, ValidationDateEqualityComparer.For<string>());
        Assert.Same(EqualityComparer<DateTimeOffset>.Default, ValidationDateEqualityComparer.For<DateTimeOffset>());
    }
}
