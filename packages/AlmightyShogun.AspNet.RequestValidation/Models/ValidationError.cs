using System.Text;
using System.Buffers.Binary;
using System.Security.Cryptography;

namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Represents a validation error before message localization.
/// </summary>
///
/// <param name="Code">The numeric error code.</param>
/// <param name="Key">The validation message key.</param>
/// <param name="Error">The machine-readable error name.</param>
/// <param name="Parameters">The positional message template arguments.</param>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal sealed record ValidationError(long Code, string Key, string Error, object?[] Parameters)
{
    /// <summary>
    /// Creates a validation error with identifiers derived from the message key.
    /// </summary>
    ///
    /// <param name="key">The validation message key.</param>
    /// <param name="parameters">The positional message template arguments.</param>
    ///
    /// <returns>The validation error.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public static ValidationError From(string key, object?[] parameters) => new(ToNumericCode(key), key, ToErrorName(key), parameters);

    /// <summary>
    /// Generates a deterministic numeric error code from the message key.
    /// </summary>
    ///
    /// <param name="key">The validation message key.</param>
    ///
    /// <returns>The first 32 bits of the SHA-256 hash as an unsigned big-endian integer.</returns>
    ///
    /// <remarks>
    /// Different message keys may produce the same numeric code.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static long ToNumericCode(string key)
    {
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(key));

        return BinaryPrimitives.ReadUInt32BigEndian(hash);
    }

    /// <summary>
    /// Converts a message key into a machine-readable error name.
    /// </summary>
    ///
    /// <param name="key">The validation message key.</param>
    ///
    /// <returns>The normalized error name, or <c>validation_error</c> if no alphanumeric characters remain.</returns>
    ///
    /// <remarks>
    /// Converts letters to lowercase and replaces sequences of non-alphanumeric
    /// characters with underscores, excluding leading and trailing separators.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static string ToErrorName(string key)
    {
        if (string.IsNullOrEmpty(key))
            return "validation_error";

        StringBuilder builder = new(key.Length);

        foreach (char character in key)
        {
            if (char.IsLetterOrDigit(character))
            {
                builder.Append(char.ToLowerInvariant(character));

                continue;
            }

            if (builder.Length > 0 && builder[^1] is not '_')
            {
                builder.Append('_');
            }
        }

        if (builder.Length > 0 && builder[^1] is '_')
        {
            builder.Length--;
        }

        return builder.Length is 0 ? "validation_error" : builder.ToString();
    }
}
