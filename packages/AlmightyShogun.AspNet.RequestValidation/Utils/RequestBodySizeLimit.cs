using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;

namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Detects request bodies whose declared length exceeds the body size limit.
/// </summary>
///
/// <author>Almighty-Shogun</author>
/// <since>Unreleased</since>
internal static class RequestBodySizeLimit
{
    /// <summary>
    /// Determines whether the request declares a content length over the body size limit.
    /// </summary>
    ///
    /// <param name="context">The current HTTP context.</param>
    ///
    /// <returns>
    /// <c>true</c> if the declared content length exceeds the body size limit; otherwise, <c>false</c>, including when either is not set.
    /// </returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    internal static bool IsDeclaredLengthExceeded(HttpContext context)
        => context.Request.ContentLength > context.Features.Get<IHttpMaxRequestBodySizeFeature>()?.MaxRequestBodySize;
}
