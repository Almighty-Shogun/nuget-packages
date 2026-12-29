using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Http;
using AlmightyShogun.AspNet.Core;
using AlmightyShogun.AspNet.Localization;
using Microsoft.Extensions.DependencyInjection;

namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Creates standardized error responses from MVC model-state errors.
/// </summary>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal static class ModelStateValidationResponseFactory
{
    /// <summary>
    /// Converts model-state errors into a standardized HTTP error result.
    /// </summary>
    ///
    /// <param name="context">The action context containing the model state.</param>
    ///
    /// <returns>
    /// A 413 error for a body-level failure whose declared content length exceeds the body size limit, an invalid-body error for any
    /// other body-level failure, or otherwise a response containing field-level errors.
    /// </returns>
    ///
    /// <exception cref="InvalidOperationException">
    /// No <see cref="IMessageResolver"/> is registered.
    /// </exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public static IActionResult Create(ActionContext context)
    {
        var messageResolver = context.HttpContext.RequestServices.GetRequiredService<IMessageResolver>();

        if (ModelStateValidationExtractor.HasBodyLevelError(context))
        {
            int statusCode = RequestBodySizeLimit.IsDeclaredLengthExceeded(context.HttpContext)
                ? StatusCodes.Status413PayloadTooLarge
                : StatusCodes.Status400BadRequest;

            return new HttpErrorResult(ValidationErrorResponseFactory.CreateInvalidBody(messageResolver, statusCode));
        }

        ValidationBag errors = ModelStateValidationExtractor.Extract(context.ModelState);

        return new HttpErrorResult(ValidationErrorResponseFactory.Create(messageResolver, errors));
    }
}
