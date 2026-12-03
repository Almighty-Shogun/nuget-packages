using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Http;
using Microsoft.Net.Http.Headers;
using AlmightyShogun.AspNet.Core;
using Microsoft.Extensions.Options;
using Microsoft.AspNetCore.Mvc.Filters;
using AlmightyShogun.AspNet.Localization;
using Microsoft.AspNetCore.Mvc.Formatters;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.ApiExplorer;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Validates MVC request bodies before model binding.
/// </summary>
/// <param name="messageResolver">The resolver used to localize error messages.</param>
/// <param name="mvcOptions">The MVC input formatter and empty-body configuration.</param>
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal sealed class RequestBodyValidationFilter(
    IMessageResolver messageResolver,
    IOptions<MvcOptions> mvcOptions
) : IAsyncResourceFilter, IOrderedFilter
{
    /// <summary>
    /// The minimum filter order, prioritizing request body validation.
    /// </summary>
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public int Order => int.MinValue;

    /// <summary>
    /// Rejects disallowed empty bodies and unsupported content types before model binding.
    /// </summary>
    /// <param name="context">The resource filter context.</param>
    /// <param name="next">The next delegate in the resource filter pipeline.</param>
    /// <returns>A task representing the filter operation.</returns>
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public async Task OnResourceExecutionAsync(ResourceExecutingContext context, ResourceExecutionDelegate next)
    {
        if (!HasBodyParameter(context.ActionDescriptor) ||
            !HasInvalidBody(context.HttpContext.Request, context.ActionDescriptor))
        {
            await next();
            return;
        }

        context.Result = new HttpErrorResult(ValidationErrorResponseFactory.Create(messageResolver, "validation.invalid-body"));
    }

    /// <summary>
    /// Determines whether the action has a body-bound parameter.
    /// </summary>
    /// <param name="actionDescriptor">The action to inspect.</param>
    /// <returns><c>true</c> if a body-bound parameter exists; otherwise, <c>false</c>.</returns>
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool HasBodyParameter(ActionDescriptor actionDescriptor)
    {
        foreach (ParameterDescriptor parameter in actionDescriptor.Parameters)
        {
            if (parameter.BindingInfo?.BindingSource == BindingSource.Body)
                return true;

            if (parameter is ControllerParameterDescriptor controllerParameter
                && controllerParameter.ParameterInfo.GetCustomAttributes(typeof(FromBodyAttribute), true).Length > 0)
                return true;
        }

        return false;
    }

    /// <summary>
    /// Checks whether the declared content length is zero.
    /// </summary>
    /// <param name="request">The HTTP request.</param>
    /// <returns><c>true</c> if the content length is zero; otherwise, <c>false</c>.</returns>
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool HasEmptyBody(HttpRequest request) => request.ContentLength == 0;

    /// <summary>
    /// Checks for a disallowed empty body or unsupported content type.
    /// </summary>
    /// <param name="request">The HTTP request.</param>
    /// <param name="actionDescriptor">The action defining body binding behavior.</param>
    /// <returns><c>true</c> if the body is rejected; otherwise, <c>false</c>.</returns>
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private bool HasInvalidBody(HttpRequest request, ActionDescriptor actionDescriptor)
    {
        if (HasEmptyBody(request))
            return !AllowsEmptyBody(actionDescriptor);

        return HasUnsupportedContentType(request);
    }

    /// <summary>
    /// Resolves parameter-level empty-body behavior, falling back to the global MVC setting.
    /// </summary>
    /// <param name="actionDescriptor">The action to inspect.</param>
    /// <returns><c>true</c> if empty bodies are allowed; otherwise, <c>false</c>.</returns>
    /// <author>Almighty-Shogun</author>
    /// <since>unreleased</since>
    private bool AllowsEmptyBody(ActionDescriptor actionDescriptor)
    {
        foreach (ParameterDescriptor parameter in actionDescriptor.Parameters)
        {
            if (parameter.BindingInfo?.BindingSource != BindingSource.Body &&
                parameter is not ControllerParameterDescriptor controllerParameterWithAttribute)
            {
                continue;
            }

            EmptyBodyBehavior behavior =
                parameter.BindingInfo?.EmptyBodyBehavior ?? EmptyBodyBehavior.Default;

            if (parameter is ControllerParameterDescriptor controllerParameter)
            {
                FromBodyAttribute? attribute = controllerParameter.ParameterInfo
                    .GetCustomAttributes(typeof(FromBodyAttribute), true)
                    .OfType<FromBodyAttribute>()
                    .FirstOrDefault();

                if (behavior == EmptyBodyBehavior.Default && attribute is not null)
                    behavior = attribute.EmptyBodyBehavior;
            }

            switch (behavior)
            {
                case EmptyBodyBehavior.Allow:
                    return true;

                case EmptyBodyBehavior.Disallow:
                    return false;

                default:
                    return mvcOptions.Value.AllowEmptyInputInBodyModelBinding;
            }
        }

        return false;
    }

    /// <summary>
    /// Checks whether the request content type is missing, invalid or unsupported.
    /// </summary>
    /// <param name="request">The HTTP request.</param>
    /// <returns><c>true</c> if the content type is rejected; otherwise, <c>false</c>.</returns>
    /// <remarks>
    /// Defers to model binding when a registered formatter does not expose supported media types.
    /// </remarks>
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private bool HasUnsupportedContentType(HttpRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.ContentType))
            return true;

        if (!MediaTypeHeaderValue.TryParse(request.ContentType, out MediaTypeHeaderValue? mediaType))
            return true;

        foreach (IInputFormatter formatter in mvcOptions.Value.InputFormatters)
        {
            IEnumerable<string>? supportedMediaTypes = GetSupportedMediaTypes(formatter);

            if (supportedMediaTypes is null)
                return false;

            if (supportedMediaTypes.Any(supported => Reads(mediaType, supported)))
                return false;
        }

        return true;
    }

    /// <summary>
    /// Retrieves the media types declared by an input formatter.
    /// </summary>
    /// <param name="formatter">The input formatter.</param>
    /// <returns>The supported media types, or <c>null</c> if unavailable.</returns>
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static IEnumerable<string>? GetSupportedMediaTypes(IInputFormatter formatter) => formatter switch
    {
        InputFormatter typed => typed.SupportedMediaTypes,
        IApiRequestFormatMetadataProvider typed => typed.GetSupportedContentTypes(contentType: null, objectType: typeof(object)),
        _ => null
    };

    /// <summary>
    /// Checks whether a supported media type covers the request media type.
    /// </summary>
    /// <param name="mediaType">The request media type.</param>
    /// <param name="supported">The formatter's supported media type.</param>
    /// <returns><c>true</c> if the media types are compatible; otherwise, <c>false</c>.</returns>
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool Reads(MediaTypeHeaderValue mediaType, string supported)
        => MediaTypeHeaderValue.TryParse(supported, out MediaTypeHeaderValue? supportedType) && mediaType.IsSubsetOf(supportedType);
}
