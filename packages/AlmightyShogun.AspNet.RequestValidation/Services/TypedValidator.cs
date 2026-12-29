namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Validates a request of one runtime type through a compiled call to the request validator.
/// </summary>
///
/// <param name="validator">The validator instance.</param>
/// <param name="request">The request object to validate.</param>
/// <param name="cancellationToken">The cancellation token for validation.</param>
///
/// <returns>A task containing the collected validation errors.</returns>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal delegate Task<ValidationBag> TypedValidator(
    RequestValidator validator,
    object request,
    CancellationToken cancellationToken = default
);
