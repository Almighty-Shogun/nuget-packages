using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Http;
using Microsoft.Net.Http.Headers;
using AlmightyShogun.AspNet.Core;
using Microsoft.Extensions.Options;
using Microsoft.AspNetCore.Mvc.Filters;
using AlmightyShogun.AspNet.Localization;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc.Formatters;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.ApiExplorer;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Validates MVC request bodies before model binding.
/// </summary>
///
/// <param name="messageResolver">The resolver used to localize error messages.</param>
/// <param name="mvcOptions">The MVC input formatter and empty-body configuration.</param>
///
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
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public int Order => int.MinValue;

    /// <summary>
    /// Rejects disallowed empty bodies and unsupported content types before model binding.
    /// </summary>
    ///
    /// <param name="context">The resource filter context.</param>
    /// <param name="next">The next delegate in the resource filter pipeline.</param>
    ///
    /// <returns>A task representing the filter operation.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public async Task OnResourceExecutionAsync(ResourceExecutingContext context, ResourceExecutionDelegate next)
    {
        if (!HasInvalidBody(context.HttpContext.Request, context.ActionDescriptor))
        {
            await next();

            return;
        }

        context.Result = new HttpErrorResult(HasEmptyBody(context.HttpContext.Request)
            ? ValidationErrorResponseFactory.CreateInvalidBody(messageResolver)
            : ValidationErrorResponseFactory.CreateInvalidBody(messageResolver, StatusCodes.Status415UnsupportedMediaType));
    }

    /// <summary>
    /// Determines whether the action has a body-bound parameter.
    /// </summary>
    ///
    /// <param name="actionDescriptor">The action to inspect.</param>
    ///
    /// <returns><c>true</c> if a body-bound parameter exists; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool HasBodyParameter(ActionDescriptor actionDescriptor) => actionDescriptor.Parameters.Any(IsBodyParameter);

    /// <summary>
    /// Determines whether a parameter is bound from the request body.
    /// </summary>
    ///
    /// <param name="parameter">The parameter to inspect.</param>
    ///
    /// <returns><c>true</c> if the parameter is body-bound; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool IsBodyParameter(ParameterDescriptor parameter)
    {
        if (parameter.BindingInfo?.BindingSource == BindingSource.Body)
            return true;

        return parameter is ControllerParameterDescriptor controllerParameter
               && controllerParameter.ParameterInfo.GetCustomAttributes(typeof(FromBodyAttribute), true).Length > 0;
    }

    /// <summary>
    /// Determines whether the action has a form-bound parameter.
    /// </summary>
    ///
    /// <param name="actionDescriptor">The action to inspect.</param>
    ///
    /// <returns><c>true</c> if a form-bound parameter exists; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool HasFormParameter(ActionDescriptor actionDescriptor) => actionDescriptor.Parameters.Any(IsFormParameter);

    /// <summary>
    /// Determines whether a parameter is bound from a form field or a form file.
    /// </summary>
    ///
    /// <param name="parameter">The parameter to inspect.</param>
    ///
    /// <returns><c>true</c> if the parameter is form-bound; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool IsFormParameter(ParameterDescriptor parameter)
    {
        if (parameter.BindingInfo?.BindingSource == BindingSource.Form || parameter.BindingInfo?.BindingSource == BindingSource.FormFile)
            return true;

        return parameter is ControllerParameterDescriptor controllerParameter
               && controllerParameter.ParameterInfo.GetCustomAttributes(typeof(FromFormAttribute), true).Length > 0;
    }

    /// <summary>
    /// Checks whether the request has no body.
    /// </summary>
    ///
    /// <param name="request">The HTTP request.</param>
    ///
    /// <returns>
    /// <c>true</c> if the declared content length is zero or the server reports that the request cannot have a body; otherwise,
    /// <c>false</c>.
    /// </returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool HasEmptyBody(HttpRequest request)
        => request.ContentLength is 0 || request.HttpContext.Features.Get<IHttpRequestBodyDetectionFeature>()?.CanHaveBody is false;

    /// <summary>
    /// Checks for a disallowed empty body or unsupported content type.
    /// </summary>
    ///
    /// <param name="request">The HTTP request.</param>
    /// <param name="actionDescriptor">The action defining body binding behavior.</param>
    ///
    /// <returns>
    /// <c>true</c> if a body-bound action gets a disallowed empty body or a content type no input formatter reads, or a form-bound action
    /// gets an empty body or a body without a form content type; otherwise, <c>false</c>.
    /// </returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private bool HasInvalidBody(HttpRequest request, ActionDescriptor actionDescriptor)
    {
        if (HasBodyParameter(actionDescriptor))
            return HasEmptyBody(request) ? !AllowsEmptyBody(actionDescriptor) : HasUnsupportedContentType(request);

        if (!HasFormParameter(actionDescriptor))
            return false;

        // Minimal APIs reject an empty form body even for a nullable or defaulted form parameter, so no form parameter is optional here.
        return HasEmptyBody(request) || !request.HasFormContentType;
    }

    /// <summary>
    /// Resolves parameter-level empty-body behavior, falling back to the global MVC setting.
    /// </summary>
    ///
    /// <param name="actionDescriptor">The action to inspect.</param>
    ///
    /// <returns><c>true</c> if empty bodies are allowed; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private bool AllowsEmptyBody(ActionDescriptor actionDescriptor)
    {
        foreach (ParameterDescriptor parameter in actionDescriptor.Parameters)
        {
            if (!IsBodyParameter(parameter)) continue;

            EmptyBodyBehavior behavior = parameter.BindingInfo?.EmptyBodyBehavior ?? EmptyBodyBehavior.Default;

            if (parameter is not ControllerParameterDescriptor controllerParameter)
            {
                return behavior switch
                {
                    EmptyBodyBehavior.Allow => true,
                    EmptyBodyBehavior.Disallow => false,
                    _ => mvcOptions.Value.AllowEmptyInputInBodyModelBinding
                };
            }

            FromBodyAttribute? attribute = controllerParameter.ParameterInfo
                .GetCustomAttributes(typeof(FromBodyAttribute), true)
                .OfType<FromBodyAttribute>()
                .FirstOrDefault();

            if (behavior is EmptyBodyBehavior.Default && attribute is not null)
            {
                behavior = attribute.EmptyBodyBehavior;
            }

            return behavior switch
            {
                EmptyBodyBehavior.Allow => true,
                EmptyBodyBehavior.Disallow => false,
                _ => mvcOptions.Value.AllowEmptyInputInBodyModelBinding
            };
        }

        return false;
    }

    /// <summary>
    /// Checks whether the request content type is missing, invalid or unsupported.
    /// </summary>
    ///
    /// <param name="request">The HTTP request.</param>
    ///
    /// <returns><c>true</c> if the content type is rejected; otherwise, <c>false</c>.</returns>
    ///
    /// <remarks>
    /// Defers to model binding when a registered formatter does not expose supported media types.
    /// </remarks>
    ///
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
    ///
    /// <param name="formatter">The input formatter.</param>
    ///
    /// <returns>The supported media types, or <c>null</c> if unavailable.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static IEnumerable<string>? GetSupportedMediaTypes(IInputFormatter formatter) => formatter switch
    {
        InputFormatter typed => typed.SupportedMediaTypes,
        IApiRequestFormatMetadataProvider typed => typed.GetSupportedContentTypes(null, typeof(object)),
        _ => null
    };

    /// <summary>
    /// Checks whether a supported media type covers the request media type.
    /// </summary>
    ///
    /// <param name="mediaType">The request media type.</param>
    /// <param name="supported">The formatter's supported media type.</param>
    ///
    /// <returns><c>true</c> if the media types are compatible; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool Reads(MediaTypeHeaderValue mediaType, string supported)
        => MediaTypeHeaderValue.TryParse(supported, out MediaTypeHeaderValue? supportedType) && mediaType.IsSubsetOf(supportedType);
}
