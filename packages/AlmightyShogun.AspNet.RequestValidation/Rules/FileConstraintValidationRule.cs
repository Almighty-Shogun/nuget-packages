using Microsoft.AspNetCore.Http;

namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Validates file uploads by presence, image format, extension, MIME type, or image dimensions.
/// Null and empty values pass validation. A single zero-length upload passes every mode except uploaded mode.
/// </summary>
///
/// <typeparam name="TRequest">The request type.</typeparam>
/// <typeparam name="TProperty">The property type. Supports single and multiple file uploads.</typeparam>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal sealed class FileConstraintValidationRule<TRequest, TProperty>
    : IPropertyValidationRule<TRequest, TProperty> where TRequest : class
{
    /// <summary>
    /// The file constraint mode.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private readonly FileConstraintMode _mode;

    /// <summary>
    /// The original constraint values used in validation messages.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private readonly IReadOnlyList<string> _values;

    /// <summary>
    /// The normalized constraint values used for comparison.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private readonly IReadOnlySet<string> _normalizedValues;

    /// <summary>
    /// The image dimension constraints, used only in dimension modes.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private readonly ImageDimensionConstraints? _dimensionConstraints;

    /// <summary>
    /// Initializes a new instance of the file constraint validation rule.
    /// </summary>
    ///
    /// <param name="mode">The file constraint mode.</param>
    /// <param name="values">The extension or MIME type constraints, required in the extension and MIME type modes.</param>
    /// <param name="dimensionConstraints">The optional image dimension constraints.</param>
    ///
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="values"/> is null or empty in an extension or MIME type mode, or holds an extension with no known MIME type
    /// in <see cref="FileConstraintMode.Mimes"/> mode. The exception names the public parameter of the mode: <c>extensions</c>,
    /// <c>mimes</c> or <c>mimeTypes</c>.
    /// </exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public FileConstraintValidationRule(
        FileConstraintMode mode,
        IReadOnlyList<string>? values = null,
        ImageDimensionConstraints? dimensionConstraints = null
    )
    {
        string parameterName = mode switch
        {
            FileConstraintMode.Extensions => "extensions",
            FileConstraintMode.Mimes => "mimes",
            FileConstraintMode.MimeTypes => "mimeTypes",
            _ => nameof(values)
        };

        _mode = mode;
        _values = mode is FileConstraintMode.Extensions or FileConstraintMode.Mimes or FileConstraintMode.MimeTypes
            ? ValidationRuleArguments.RequireAny(values ?? [], parameterName)
            : values ?? [];
        _dimensionConstraints = dimensionConstraints;
        _normalizedValues = mode switch
        {
            FileConstraintMode.Extensions => ValidationFile.NormalizeExtensions(_values),
            FileConstraintMode.Mimes => ValidationFile.ResolveMimeTypes(_values, parameterName),
            FileConstraintMode.MimeTypes => ValidationFile.NormalizeMimeTypes(_values),
            _ => new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        };
    }

    /// <inheritdoc />
    public async ValueTask<ValidationRuleResult> ValidateAsync(
        TRequest request,
        TProperty? value,
        string field,
        IServiceProvider serviceProvider,
        CancellationToken cancellationToken = default
    )
    {
        if (ValidationValue.IsEmpty(value) && !(_mode is FileConstraintMode.Uploaded && value is IFormFile))
            return ValidationRuleResult.Success();

        if (!ValidationFile.TryGetFiles(value, out IReadOnlyList<IFormFile> files))
            return ValidationRuleResult.Failure(GetMessageKey(), GetMessageParameters(field));

        bool isValid = _mode switch
        {
            FileConstraintMode.Uploaded => files.All(file => file.Length > 0),
            FileConstraintMode.Image => await AreAllImagesAsync(files, cancellationToken),
            FileConstraintMode.Extensions => files.All(file => ValidationFile.HasExtension(file, _normalizedValues)),
            FileConstraintMode.Mimes => files.All(file => ValidationFile.HasMimeType(file, _normalizedValues)),
            FileConstraintMode.MimeTypes => files.All(file => ValidationFile.HasMimeType(file, _normalizedValues)),
            FileConstraintMode.Dimensions or FileConstraintMode.MinDimensions or FileConstraintMode.MaxDimensions
                => await HasValidDimensionsAsync(files, cancellationToken),
            _ => throw new InvalidOperationException($"Unsupported FileConstraintMode value '{_mode}'.")
        };

        return isValid ? ValidationRuleResult.Success() : ValidationRuleResult.Failure(GetMessageKey(), GetMessageParameters(field));
    }

    /// <summary>
    /// Checks whether all uploaded files have recognized image signatures.
    /// </summary>
    ///
    /// <param name="files">The uploaded files.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    ///
    /// <returns><c>true</c> if all files have valid image signatures; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static async Task<bool> AreAllImagesAsync(IReadOnlyList<IFormFile> files, CancellationToken cancellationToken)
    {
        foreach (IFormFile file in files)
        {
            if (!await ValidationFile.IsImageAsync(file, cancellationToken))
                return false;
        }

        return true;
    }

    /// <summary>
    /// Checks whether all uploaded files satisfy the configured image dimension constraints.
    /// </summary>
    ///
    /// <param name="files">The uploaded files.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    ///
    /// <returns><c>true</c> if all dimensions are readable and satisfy the constraints; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private async Task<bool> HasValidDimensionsAsync(IReadOnlyList<IFormFile> files, CancellationToken cancellationToken)
    {
        if (_dimensionConstraints is null)
            return false;

        foreach (IFormFile file in files)
        {
            ImageDimensionRange? dimensions = await ImageDimensionsReader.TryReadAsync(file, cancellationToken);

            if (dimensions is null || !MatchesDimensions(dimensions))
                return false;
        }

        return true;
    }

    /// <summary>
    /// Checks image dimensions against the configured exact, minimum, or maximum constraints.
    /// Only image and dimension modes read file contents; other modes use metadata.
    /// </summary>
    ///
    /// <param name="dimensions">The smallest and largest dimensions read from the image header.</param>
    ///
    /// <returns><c>true</c> if the dimensions satisfy the constraints; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private bool MatchesDimensions(ImageDimensionRange dimensions) => _mode switch
    {
        FileConstraintMode.Dimensions => _dimensionConstraints!.MatchesExact(dimensions),
        FileConstraintMode.MinDimensions => _dimensionConstraints!.MatchesMinimum(dimensions),
        FileConstraintMode.MaxDimensions => _dimensionConstraints!.MatchesMaximum(dimensions),
        _ => throw new InvalidOperationException($"Unsupported FileConstraintMode dimension value '{_mode}'.")
    };

    /// <summary>
    /// Resolves the validation message key for the configured mode.
    /// </summary>
    ///
    /// <returns>The validation message key.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private string GetMessageKey() => _mode switch
    {
        FileConstraintMode.Uploaded => "validation.uploaded",
        FileConstraintMode.Image => "validation.image",
        FileConstraintMode.Extensions => "validation.extensions",
        FileConstraintMode.Mimes => "validation.mimes",
        FileConstraintMode.MimeTypes => "validation.mimetypes",
        FileConstraintMode.Dimensions or FileConstraintMode.MinDimensions or FileConstraintMode.MaxDimensions => "validation.dimensions",
        _ => throw new InvalidOperationException($"Unsupported FileConstraintMode value '{_mode}'.")
    };

    /// <summary>
    /// Resolves the validation message parameters for the configured mode.
    /// </summary>
    ///
    /// <param name="field">The validated field name.</param>
    ///
    /// <returns>
    /// <paramref name="field"/> for uploaded mode, joined constraint values for extension
    /// and MIME type modes, or an empty array otherwise.
    /// </returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private object?[] GetMessageParameters(string field) => _mode switch
    {
        FileConstraintMode.Uploaded => [field],
        FileConstraintMode.Extensions or FileConstraintMode.Mimes or FileConstraintMode.MimeTypes
            => [ValidationDisplay.JoinValues(_values)],
        _ => []
    };
}
