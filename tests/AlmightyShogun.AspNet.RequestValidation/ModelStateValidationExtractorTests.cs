using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class ModelStateValidationExtractorTests
{
    [Theory]
    [InlineData("$.count", "count")]
    [InlineData("$.Count", "Count")]
    [InlineData("$.items[0].name", "items[0].name")]
    [InlineData("$.items[0]", "items[0]")]
    [InlineData("$['display name']", "display name")]
    [InlineData("$['it\\'s']", "it's")]
    [InlineData("$['a.b'].c", "a.b.c")]
    [InlineData("$[0].name", "[0].name")]
    public void TryGetBodyField_WhenThePathPointsInsideTheBody_ReturnsTheFieldAsWritten(string path, string field)
    {
        Assert.True(ModelStateValidationExtractor.TryGetBodyField(path, out string? result));
        Assert.Equal(field, result);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("$")]
    [InlineData("$.")]
    [InlineData("count")]
    [InlineData("$count")]
    public void TryGetBodyField_WhenThePathIsTheBodyItselfOrNotAJsonPath_ReturnsFalse(string? path)
    {
        Assert.False(ModelStateValidationExtractor.TryGetBodyField(path, out string? field));
        Assert.Null(field);
    }

    [Fact]
    public void Extract_WhenKeysAreModelBindingNames_CamelCasesEachSegment()
    {
        ModelStateDictionary modelState = new();

        modelState.AddModelError("Items[0].Name", "The value is invalid.");
        modelState.AddModelError("", "Something is wrong.");

        IReadOnlyDictionary<string, ValidationRuleError> errors = Describe(modelState);

        Assert.Equal("validation.invalid", errors["items[0].name"].ErrorDescription);
        Assert.Equal("validation.invalid", errors["request"].ErrorDescription);
    }

    [Fact]
    public void Extract_WhenAKeyIsAJsonPath_KeepsThePathAsWritten()
    {
        ModelStateDictionary modelState = new();

        modelState.AddModelError("$.Display_Name", "The JSON value could not be converted.");

        Assert.Equal("Display_Name", Assert.Single(Describe(modelState)).Key);
    }

    [Fact]
    public void Extract_WhenAnErrorCarriesAnException_ReportsValidationJson()
    {
        ModelStateDictionary modelState = new();

        modelState.TryAddModelException("Count", new FormatException("Not a number."));

        Assert.Equal("validation.json", Describe(modelState)["count"].ErrorDescription);
    }

    [Fact]
    public void Extract_WhenAnErrorHasNoMessage_ReportsValidationRequired()
    {
        ModelStateDictionary modelState = new();

        modelState.AddModelError("Name", "");

        Assert.Equal("validation.required", Describe(modelState)["name"].ErrorDescription);
    }

    [Fact]
    public void Extract_WhenAnEntryHasNoErrors_SkipsIt()
    {
        ModelStateDictionary modelState = new();

        modelState.SetModelValue("Name", "value", "value");

        Assert.Empty(Describe(modelState));
    }

    private static IReadOnlyDictionary<string, ValidationRuleError> Describe(ModelStateDictionary modelState)
        => ModelStateValidationExtractor.Extract(modelState).ToErrorDictionary(new EchoMessageResolver());
}
