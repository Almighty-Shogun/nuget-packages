namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Validates the runtime type or shape of a value.
/// Null and empty values pass <see cref="TypeMode.Array"/>, <see cref="TypeMode.List"/>, and
/// <see cref="TypeMode.File"/> validation. <see cref="TypeMode.String"/> and
/// <see cref="TypeMode.Boolean"/> apply their own emptiness semantics.
/// </summary>
/// 
/// <typeparam name="TRequest">The request type.</typeparam>
/// <typeparam name="TProperty">The property type, validated according to its runtime value.</typeparam>
/// <param name="mode">The type validation mode.</param>
/// 
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal sealed class TypeValidationRule<TRequest, TProperty>(
    TypeMode mode
) : IPropertyValidationRule<TRequest, TProperty> where TRequest : class
{
    /// <inheritdoc />
    public ValueTask<ValidationRuleResult> ValidateAsync(
        TRequest request,
        TProperty? value,
        string field,
        IServiceProvider serviceProvider,
        CancellationToken cancellationToken = default
    )
    {
        bool isValid = mode switch
        {
            TypeMode.String => ValidationValue.IsString(value),
            TypeMode.Boolean => ValidationValue.IsBoolean(value),
            TypeMode.Array => ValidationValue.IsEmpty(value) || ValidationCollection.IsArrayLike(value),
            TypeMode.List => ValidationValue.IsEmpty(value) || ValidationCollection.IsListLike(value),
            TypeMode.File => ValidationValue.IsEmpty(value) || ValidationFile.TryGetFiles(value, out _),
            _ => throw new InvalidOperationException($"Unsupported TypeMode value '{mode}'.")
        };

        return ValueTask.FromResult(isValid ? ValidationRuleResult.Success() : ValidationRuleResult.Failure(GetMessageKey()));
    }

    /// <summary>
    /// Resolves the validation message key for the configured mode.
    /// </summary>
    /// 
    /// <returns>The validation message key.</returns>
    /// 
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private string GetMessageKey() => mode switch
    {
        TypeMode.String => "validation.string",
        TypeMode.Boolean => "validation.boolean",
        TypeMode.Array => "validation.array",
        TypeMode.List => "validation.list",
        TypeMode.File => "validation.file",
        _ => throw new InvalidOperationException($"Unsupported TypeMode value '{mode}'.")
    };
}
