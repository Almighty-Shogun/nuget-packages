using Microsoft.AspNetCore.Http;
using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.StaticFiles;

namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Provides file extraction, metadata validation and image detection helpers.
/// </summary>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
[SuppressMessage("Performance", "CA1865:Use char overload")]
internal static class ValidationFile
{
    /// <summary>
    /// The provider used to resolve MIME types from file extensions.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static readonly FileExtensionContentTypeProvider _contentTypeProvider = new();

    /// <summary>
    /// Extracts uploaded files from a single file or a file collection.
    /// </summary>
    ///
    /// <param name="value">The value to inspect.</param>
    /// <param name="files">The resolved files, or an empty list for an unsupported value.</param>
    ///
    /// <returns><c>true</c> if the value is a supported file type or collection; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public static bool TryGetFiles(object? value, out IReadOnlyList<IFormFile> files)
    {
        (bool isValid, IReadOnlyList<IFormFile> resolvedFiles) = value switch
        {
            IFormFile typed => (true, [typed]),
            IEnumerable<IFormFile> typed => (true, typed.ToArray()),
            _ => (false, [])
        };

        files = resolvedFiles;

        return isValid;
    }

    /// <summary>
    /// Checks whether the file name has an allowed extension.
    /// </summary>
    ///
    /// <param name="file">The uploaded file.</param>
    /// <param name="allowedExtensions">The permitted extensions without leading dots.</param>
    ///
    /// <returns><c>true</c> if the extension is allowed; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public static bool HasExtension(IFormFile file, IReadOnlySet<string> allowedExtensions)
    {
        string extension = Path.GetExtension(file.FileName);

        if (extension.StartsWith(".", StringComparison.Ordinal))
        {
            extension = extension[1..];
        }

        return allowedExtensions.Contains(extension);
    }

    /// <summary>
    /// Checks whether the declared content type is allowed.
    /// </summary>
    ///
    /// <param name="file">The uploaded file.</param>
    /// <param name="allowedMimeTypes">The permitted MIME types.</param>
    ///
    /// <returns><c>true</c> if the content type is non-empty and allowed; otherwise, <c>false</c>.</returns>
    ///
    /// <remarks>
    /// Checks client-provided metadata without inspecting file contents.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public static bool HasMimeType(IFormFile file, IReadOnlySet<string> allowedMimeTypes)
        => file.ContentType.Length > 0 && allowedMimeTypes.Contains(file.ContentType);

    /// <summary>
    /// Checks whether a file begins with a recognized image signature.
    /// </summary>
    ///
    /// <param name="file">The uploaded file.</param>
    /// <param name="cancellationToken">The token used to cancel the read operation.</param>
    ///
    /// <returns>A task containing <c>true</c> if the signature is recognized; otherwise, <c>false</c>.</returns>
    ///
    /// <exception cref="OperationCanceledException">
    /// The operation was canceled.
    /// </exception>
    ///
    /// <remarks>
    /// Does not rely on file names or declared content types and does not validate the entire image.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public static Task<bool> IsImageAsync(IFormFile file, CancellationToken cancellationToken)
        => ImageSignature.IsImageAsync(file, cancellationToken);

    /// <summary>
    /// Removes leading dots from extensions and collects them into a case-insensitive set.
    /// </summary>
    ///
    /// <param name="extensions">The extensions to normalize.</param>
    ///
    /// <returns>The normalized extension set.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public static IReadOnlySet<string> NormalizeExtensions(IEnumerable<string> extensions) => extensions
        .Select(extension => extension.StartsWith(".", StringComparison.Ordinal) ? extension[1..] : extension)
        .ToHashSet(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Collects MIME types into a case-insensitive set.
    /// </summary>
    ///
    /// <param name="mimeTypes">The MIME types to normalize.</param>
    ///
    /// <returns>The normalized MIME type set.</returns>
    ///
    /// <remarks>
    /// Surrounding whitespace is not trimmed.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public static IReadOnlySet<string> NormalizeMimeTypes(IEnumerable<string> mimeTypes)
        => mimeTypes.ToHashSet(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Resolves MIME types from explicit MIME values or file extensions.
    /// </summary>
    ///
    /// <param name="mimeTypesOrExtensions">The MIME types or extensions to resolve.</param>
    /// <param name="parameterName">The parameter name used in the exception.</param>
    ///
    /// <returns>The resolved case-insensitive MIME type set.</returns>
    ///
    /// <exception cref="ArgumentOutOfRangeException">
    /// An extension has no known MIME type.
    /// </exception>
    ///
    /// <remarks>
    /// Values containing a slash are accepted directly.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public static IReadOnlySet<string> ResolveMimeTypes(IEnumerable<string> mimeTypesOrExtensions, string parameterName)
    {
        HashSet<string> mimeTypes = new(StringComparer.OrdinalIgnoreCase);
        List<string> unknownExtensions = [];

        foreach (string value in mimeTypesOrExtensions)
        {
            if (value.Contains('/', StringComparison.Ordinal))
            {
                mimeTypes.Add(value);

                continue;
            }

            string extension = value.StartsWith(".", StringComparison.Ordinal) ? value : "." + value;

            if (_contentTypeProvider.TryGetContentType("file" + extension, out string? contentType))
            {
                mimeTypes.Add(contentType);
            }
            else
            {
                unknownExtensions.Add(value);
            }
        }

        if (unknownExtensions.Count is 0)
            return mimeTypes;

        string unknown = ValidationDisplay.JoinValues(unknownExtensions.Select(extension => $"'{extension}'"));

        throw new ArgumentOutOfRangeException(parameterName, $"No MIME type is known for the file extensions {unknown}.");
    }
}
