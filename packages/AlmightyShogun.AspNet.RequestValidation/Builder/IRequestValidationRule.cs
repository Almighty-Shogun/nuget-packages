namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Defines a set of validation rules for a request field.
/// </summary>
///
/// <typeparam name="TRequest">The request type.</typeparam>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal interface IRequestValidationRule<TRequest> where TRequest : class
{
    /// <summary>
    /// The client-facing field name used to report validation errors.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    string FieldName { get; }

    /// <summary>
    /// Attempts to merge another compatible rule set into this one.
    /// </summary>
    ///
    /// <param name="rule">The request validation rule to merge.</param>
    ///
    /// <returns><c>true</c> if the rule was merged; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    bool TryMerge(IRequestValidationRule<TRequest> rule);

    /// <summary>
    /// Removes duplicate rules and orders the remaining rules by execution priority.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    void DeduplicateRules();

    /// <summary>
    /// Validates the field and records its first validation failure, if any.
    /// </summary>
    ///
    /// <param name="request">The request being validated.</param>
    /// <param name="errors">The collection in which validation errors are recorded.</param>
    /// <param name="serviceProvider">The service provider used to resolve validation dependencies.</param>
    /// <param name="cancellationToken">The cancellation token for the validation operation.</param>
    ///
    /// <returns>A task representing the field validation operation.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    ValueTask ValidateAsync(
        TRequest request,
        ValidationBag errors,
        IServiceProvider serviceProvider,
        CancellationToken cancellationToken = default
    );
}
