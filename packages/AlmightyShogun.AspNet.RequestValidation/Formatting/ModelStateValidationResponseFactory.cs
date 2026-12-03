using Microsoft.AspNetCore.Mvc;
using AlmightyShogun.AspNet.Core;
using AlmightyShogun.AspNet.Localization;
using Microsoft.Extensions.DependencyInjection;

namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Creates standardized error responses from MVC model-state errors.
/// </summary>
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal static class ModelStateValidationResponseFactory
{
    /// <summary>
    /// Converts model-state errors into a standardized HTTP error result.
    /// </summary>
    /// <param name="context">The action context containing the model state.</param>
    /// <returns>
    /// An invalid-body error for body-level failures; otherwise, a response containing field-level errors.
    /// </returns>
    /// <exception cref="InvalidOperationException">
    /// No <see cref="IMessageResolver"/> is registered.
    /// </exception>
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public static IActionResult Create(ActionContext context)
    {
        var messageResolver = context.HttpContext.RequestServices.GetRequiredService<IMessageResolver>();

        if (ModelStateValidationExtractor.HasBodyLevelError(context))
            return new HttpErrorResult(ValidationErrorResponseFactory.Create(messageResolver, "validation.invalid-body"));

        ValidationBag errors = ModelStateValidationExtractor.Extract(context.ModelState);

        return new HttpErrorResult(ValidationErrorResponseFactory.Create(messageResolver, errors));
    }
}
