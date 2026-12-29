namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class ValidationBagTests
{
    [Fact]
    public void HasErrors_WhenNothingWasAdded_IsFalse()
    {
        ValidationBag errors = new();

        Assert.False(errors.HasErrors);
        Assert.False(errors.HasError("email"));
        Assert.Empty(errors.ToErrorDictionary(new EchoMessageResolver()));
    }

    [Fact]
    public void ToErrorDictionary_WhenAFieldHasSeveralErrors_KeepsItsFirst()
    {
        ValidationBag errors = new();

        errors.Add("email", "validation.required");
        errors.Add("email", "validation.email");

        ValidationRuleError error = Assert.Single(errors.ToErrorDictionary(new EchoMessageResolver())).Value;

        Assert.Equal("validation.required", error.ErrorDescription);
    }

    [Fact]
    public void Add_WhenAFieldDiffersOnlyInCase_TreatsItAsTheSameField()
    {
        ValidationBag errors = new();

        errors.Add("email", "validation.required");
        errors.Add("Email", "validation.email");

        IReadOnlyDictionary<string, ValidationRuleError> dictionary = errors.ToErrorDictionary(new EchoMessageResolver());

        Assert.True(errors.HasError("EMAIL"));
        Assert.Equal("email", Assert.Single(dictionary).Key);
        Assert.Equal("validation.required", dictionary["EMAIL"].ErrorDescription);
    }

    [Fact]
    public void ToErrorDictionary_WhenAnErrorHasParameters_ResolvesTheMessageWithThem()
    {
        ValidationBag errors = new();

        errors.Add("name", "validation.between.string", 2, 8);

        ValidationRuleError error = errors.ToErrorDictionary(new EchoMessageResolver())["name"];

        Assert.Equal("validation.between.string(2, 8)", error.ErrorDescription);
        Assert.Equal("validation_between_string", error.Error);
        Assert.Equal(ValidationError.From("validation.between.string", []).Code, error.Code);
    }
}
