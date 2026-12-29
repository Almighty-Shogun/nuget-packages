using System.Text;
using Microsoft.AspNetCore.Mvc;
using System.Text.RegularExpressions;
using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Converts MVC model-state errors into standardized validation errors.
/// </summary>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal static partial class ModelStateValidationExtractor
{
    /// <summary>
    /// Checks whether model state contains a body-level error.
    /// </summary>
    ///
    /// <param name="context">The MVC action context.</param>
    ///
    /// <returns><c>true</c> if a body-level error exists; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public static bool HasBodyLevelError(ActionContext context)
    {
        HashSet<string> bodyParameterNames = GetBodyParameterNames(context);

        foreach ((string key, ModelStateEntry? entry) in context.ModelState)
        {
            if (entry.Errors.Count is 0) continue;

            if (IsBodyLevelKey(key, bodyParameterNames))
                return true;
        }

        return false;
    }

    /// <summary>
    /// Extracts model-state errors using normalized field paths and validation message keys.
    /// </summary>
    ///
    /// <param name="modelState">The model state dictionary.</param>
    ///
    /// <returns>The collected validation errors.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public static ValidationBag Extract(ModelStateDictionary modelState)
    {
        ValidationBag errors = new();

        foreach ((string key, ModelStateEntry? entry) in modelState)
        {
            if (entry.Errors.Count is 0) continue;

            string field = TryGetBodyField(key, out string? bodyField) ? bodyField : ToFieldPath(key);

            foreach (ModelError error in entry.Errors)
            {
                errors.Add(field, ResolveErrorKey(error));
            }
        }

        return errors;
    }

    /// <summary>
    /// Attempts to resolve the field a JSON read failure points at, as the field path a model-state error on that property reports.
    /// </summary>
    ///
    /// <param name="jsonPath">The JSON path where the reader stopped, such as <c>$.items[0].name</c>.</param>
    /// <param name="field">The field path, such as <c>items[0].name</c>, or <c>null</c> when this method returns <c>false</c>.</param>
    ///
    /// <returns>
    /// <c>true</c> if a property or an index follows the root marker; otherwise, <c>false</c>, including for a missing path, the root
    /// marker alone, or an empty property name.
    /// </returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    public static bool TryGetBodyField(string? jsonPath, [NotNullWhen(true)] out string? field)
    {
        if (jsonPath is not { Length: > 1 } || jsonPath[0] is not '$' || jsonPath[1] is not ('.' or '['))
        {
            field = null;

            return false;
        }

        field = FromJsonPath(jsonPath);

        if (field is not ("" or "."))
            return true;

        field = null;

        return false;
    }

    /// <summary>
    /// Collects parameter names identified as body-bound by binding metadata or attributes.
    /// </summary>
    ///
    /// <param name="context">The MVC action context.</param>
    ///
    /// <returns>A case-insensitive set of body-bound parameter names.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static HashSet<string> GetBodyParameterNames(ActionContext context)
    {
        HashSet<string> names = new(StringComparer.OrdinalIgnoreCase);

        foreach (ParameterDescriptor parameter in context.ActionDescriptor.Parameters)
        {
            if (parameter.BindingInfo?.BindingSource == BindingSource.Body)
            {
                names.Add(parameter.Name);
            }

            bool hasFromBody = parameter is ControllerParameterDescriptor controllerParameter
                               && controllerParameter.ParameterInfo.GetCustomAttributes(typeof(FromBodyAttribute), true).Length > 0;

            if (hasFromBody)
            {
                names.Add(parameter.Name);
            }
        }

        return names;
    }

    /// <summary>
    /// Determines whether a model-state key represents a body-level error.
    /// </summary>
    ///
    /// <param name="key">The model-state key.</param>
    /// <param name="bodyParameterNames">The body-bound parameter names.</param>
    ///
    /// <returns>
    /// <c>true</c> for an empty key, the JSON root marker <c>$</c> or <c>$.</c> alone, or a body parameter name;
    /// otherwise, <c>false</c>.
    /// </returns>
    ///
    /// <remarks>
    /// The System.Text.Json input formatter keys a read, parse or conversion failure by the JSON path where it stopped, so a path that
    /// continues past the root marker, such as <c>$.count</c>, names a field rather than the body.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool IsBodyLevelKey(string key, HashSet<string> bodyParameterNames)
    {
        if (string.IsNullOrEmpty(key))
            return true;

        return key is "$" or "$." || bodyParameterNames.Contains(key);
    }

    /// <summary>
    /// Converts a JSON path below the root marker into a field path that keeps its property names as the path writes them.
    /// </summary>
    ///
    /// <param name="jsonPath">The JSON path, such as <c>$.items[0].name</c> or <c>$['first name']</c>.</param>
    ///
    /// <returns>The field path, such as <c>items[0].name</c> or <c>first name</c>.</returns>
    ///
    /// <remarks>
    /// Names are not re-cased, since System.Text.Json writes them as the request spelled them. A bracketed name is unwrapped whole,
    /// keeping any dots inside it and turning an escaped <c>\'</c> back into a quote, and an index keeps its brackets.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static string FromJsonPath(string jsonPath)
    {
        StringBuilder field = new();

        var position = 1;

        for (Match segment = JsonPathSegmentRegex().Match(jsonPath, position); segment.Success; segment = segment.NextMatch())
        {
            Group name = segment.Groups["name"];

            if (name.Success)
            {
                field.Append(field.Length > 0 ? "." : string.Empty).Append(name.Value.Replace(@"\'", "'"));
            }
            else
            {
                field.Append(segment.Value);
            }

            position = segment.Index + segment.Length;
        }

        return field.Append(jsonPath.AsSpan(position)).ToString();
    }

    /// <summary>
    /// Maps a model-state error to a validation message key.
    /// </summary>
    ///
    /// <param name="error">The model-state error.</param>
    ///
    /// <returns>
    /// <c>validation.json</c> for exceptions, <c>validation.required</c> for blank
    /// error messages, or <c>validation.invalid</c> otherwise.
    /// </returns>
    ///
    /// <remarks>
    /// Original error messages are not retained, ensuring stable message keys
    /// independent of submitted values.
    /// </remarks>
    ///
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
    ///
    /// <param name="key">The model-state key.</param>
    ///
    /// <returns>The normalized full path, or <c>request</c> for an empty key.</returns>
    ///
    /// <remarks>
    /// Retains nested paths to distinguish errors on properties sharing the same leaf name.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static string ToFieldPath(string key) => string.IsNullOrEmpty(key)
        ? "request"
        : string.Join('.', key.Split('.').Select(ToPathSegment));

    /// <summary>
    /// Converts the name portion of a path segment to camel case.
    /// </summary>
    ///
    /// <param name="segment">The dot-separated path segment.</param>
    ///
    /// <returns>The normalized segment with its bracket suffix preserved.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static string ToPathSegment(string segment)
    {
        int bracketIndex = segment.IndexOf('[', StringComparison.Ordinal);

        if (bracketIndex < 0)
            return ValidationFieldName.FromDeclaredName(segment);

        return ValidationFieldName.FromDeclaredName(segment[..bracketIndex]) + segment[bracketIndex..];
    }

    /// <summary>
    /// Matches one System.Text.Json path segment: a dotted name, a bracketed name, or an index.
    /// </summary>
    ///
    /// <returns>The JSON path segment regular expression.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    [GeneratedRegex(@"\G(?:\.(?<name>[^.\[]+)|\['(?<name>.*?)(?<!\\)'\](?=$|[.\[])|\[\d+\])")]
    private static partial Regex JsonPathSegmentRegex();
}
