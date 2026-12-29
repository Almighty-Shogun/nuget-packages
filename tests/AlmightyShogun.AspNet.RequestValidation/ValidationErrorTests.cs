namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class ValidationErrorTests
{
    [Theory]
    [InlineData("validation.required", 2233456904L)]
    [InlineData("validation.min.string", 1274175671L)]
    public void From_WhenGivenAKey_DerivesAStableCodeFromIt(string key, long code)
    {
        Assert.Equal(code, ValidationError.From(key, []).Code);
    }

    [Fact]
    public void From_WhenGivenDifferentKeys_GivesDifferentCodes()
    {
        Assert.NotEqual(ValidationError.From("validation.min.string", []).Code, ValidationError.From("validation.max.string", []).Code);
    }

    [Theory]
    [InlineData("validation.required", "validation_required")]
    [InlineData("validation.min.string", "validation_min_string")]
    [InlineData("validation.invalid-body", "validation_invalid_body")]
    [InlineData("Validation..Not--Regex.", "validation_not_regex")]
    [InlineData("-validation.Unique", "validation_unique")]
    [InlineData("", "validation_error")]
    [InlineData("...", "validation_error")]
    public void From_WhenGivenAKey_DerivesTheLowercasedErrorName(string key, string error)
    {
        Assert.Equal(error, ValidationError.From(key, []).Error);
    }

    [Fact]
    public void From_WhenGivenParameters_KeepsTheKeyAndParameters()
    {
        ValidationError error = ValidationError.From("validation.between.numeric", [1, 5]);

        Assert.Equal("validation.between.numeric", error.Key);
        Assert.Equal([1, 5], error.Parameters);
    }
}
