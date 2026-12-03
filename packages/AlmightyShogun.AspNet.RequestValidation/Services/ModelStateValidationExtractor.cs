using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Converts MVC model-state errors into standardized validation errors.
/// </summary>
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal static class ModelStateValidationExtractor
{
    /// <summary>
    /// Checks whether model state contains a body-level error.
    /// </summary>
    /// <param name="context">The MVC action context.</param>
    /// <returns><c>true</c> if a body-level error exists; otherwise, <c>false</c>.</returns>
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public static bool HasBodyLevelError(ActionContext context)
    {
        HashSet<string> bodyParameterNames = GetBodyParameterNames(context);

        foreach ((string key, ModelStateEntry? entry) in context.ModelState)
        {
            if (entry.Errors.Count == 0) continue;

            if (IsBodyLevelKey(key, bodyParameterNames))
                return true;
        }

        return false;
    }

    /// <summary>
    /// Extracts model-state errors using normalized field paths and validation message keys.
    /// </summary>
    /// <param name="modelState">The model state dictionary.</param>
    /// <returns>The collected validation errors.</returns>
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public static ValidationBag Extract(ModelStateDictionary modelState)
    {
        ValidationBag errors = new();

        foreach ((string key, ModelStateEntry? entry) in modelState)
        {
            if (entry.Errors.Count == 0) continue;

            string field = ToFieldPath(ToBodyRelativeKey(key));

            foreach (ModelError error in entry.Errors)
                errors.Add(field, ResolveErrorKey(error));
        }

        return errors;
    }

    /// <summary>
    /// Collects parameter names identified as body-bound by binding metadata or attributes.
    /// </summary>
    /// <param name="context">The MVC action context.</param>
    /// <returns>A case-insensitive set of body-bound parameter names.</returns>
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static HashSet<string> GetBodyParameterNames(ActionContext context)
    {
        HashSet<string> names = new(StringComparer.OrdinalIgnoreCase);

        foreach (ParameterDescriptor parameter in context.ActionDescriptor.Parameters)
        {
            if (parameter.BindingInfo?.BindingSource == BindingSource.Body)
                names.Add(parameter.Name);

            if (parameter is ControllerParameterDescriptor controllerParameter
                && controllerParameter.ParameterInfo.GetCustomAttributes(typeof(FromBodyAttribute), true).Length > 0)
                names.Add(parameter.Name);
        }

        return names;
    }

    /// <summary>
    /// Determines whether a model-state key represents a body-level error.
    /// </summary>
    /// <param name="key">The model-state key.</param>
    /// <param name="bodyParameterNames">The body-bound parameter names.</param>
    /// <returns>
    /// <c>true</c> for an empty key, the JSON root marker or a body parameter name;
    /// otherwise, <c>false</c>.
    /// </returns>
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool IsBodyLevelKey(string key, HashSet<string> bodyParameterNames)
    {
        if (string.IsNullOrEmpty(key))
            return true;

        return key.Equals("$", StringComparison.Ordinal) || bodyParameterNames.Contains(key);
    }

    /// <summary>
    /// Removes the JSON root prefix from property and indexed paths.
    /// </summary>
    /// <param name="key">The model-state key.</param>
    /// <returns>The body-relative path, or the original key if no supported prefix exists.</returns>
    /// <remarks>
    /// Converts <c>$.age</c> to <c>age</c> and <c>$[0].age</c> to <c>[0].age</c>.
    /// A standalone root marker remains unchanged.
    /// </remarks>
    /// <author>Almighty-Shogun</author>
    /// <since>unreleased</since>
    private static string ToBodyRelativeKey(string key)
    {
        if (key.Length < 2 || key[0] != '$')
            return key;

        return key[1] switch
        {
            '.' => key[2..],
            '[' => key[1..],
            _ => key
        };
    }

    /// <summary>
    /// Maps a model-state error to a validation message key.
    /// </summary>
    /// <param name="error">The model-state error.</param>
    /// <returns>
    /// <c>validation.json</c> for exceptions, <c>validation.required</c> for blank
    /// error messages, or <c>validation.invalid</c> otherwise.
    /// </returns>
    /// <remarks>
    /// Original error messages are not retained, ensuring stable message keys
    /// independent of submitted values.
    /// </remarks>
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static string ResolveErrorKey(ModelError error)
    {
        if (error.Exception is not null)
            return "validation.json";

        return string.IsNullOrWhiteSpace(error.ErrorMessage) ? "validation.required" : "validation.invalid";
    }

    /// <summary>
    /// Normalizes a model-state key by converting its path segments to camel case.
    /// </summary>
    /// <param name="key">The model-state key.</param>
    /// <returns>The normalized full path, or <c>request</c> for an empty key.</returns>
    /// <remarks>
    /// Retains nested paths to distinguish errors on properties sharing the same leaf name.
    /// </remarks>
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static string ToFieldPath(string key) => string.IsNullOrEmpty(key)
        ? "request"
        : string.Join('.', key.Split('.').Select(ToPathSegment));

    /// <summary>
    /// Converts the name portion of a path segment to camel case.
    /// </summary>
    /// <param name="segment">The dot-separated path segment.</param>
    /// <returns>The normalized segment with its bracket suffix preserved.</returns>
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static string ToPathSegment(string segment)
    {
        int bracketIndex = segment.IndexOf('[', StringComparison.Ordinal);

        if (bracketIndex < 0)
            return ValidationFieldName.FromDeclaredName(segment);

        return ValidationFieldName.FromDeclaredName(segment[..bracketIndex]) + segment[bracketIndex..];
    }
}
