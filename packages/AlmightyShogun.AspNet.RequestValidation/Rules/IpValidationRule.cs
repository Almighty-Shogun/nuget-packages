using System.Net;
using System.Net.Sockets;

namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Validates an IP address against the configured address family.
/// Null and empty values pass validation.
/// </summary>
///
/// <typeparam name="TRequest">The request type.</typeparam>
/// <typeparam name="TProperty">The property type. Non-empty values must be readable as text.</typeparam>
/// <param name="mode">The IP address family to validate against.</param>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal sealed class IpValidationRule<TRequest, TProperty>(
    IpMode mode
) : IPropertyValidationRule<TRequest, TProperty> where TRequest : class
{
    /// <inheritdoc />
    public ValueTask<ValidationRuleResult> ValidateAsync(
        TRequest request,
        TProperty? value,
        string field,
        IServiceProvider serviceProvider,
        CancellationToken cancellationToken = default
    )
    {
        if (ValidationValue.IsEmpty(value))
            return ValueTask.FromResult(ValidationRuleResult.Success());

        if (!ValidationValue.TryGetText(value, out string text) || !IPAddress.TryParse(text, out IPAddress? address))
            return ValueTask.FromResult(ValidationRuleResult.Failure(GetMessageKey()));

        if (address.AddressFamily is AddressFamily.InterNetwork && !IsDottedQuad(text))
            return ValueTask.FromResult(ValidationRuleResult.Failure(GetMessageKey()));

        bool isValid = mode switch
        {
            IpMode.Any => true,
            IpMode.Ipv4 => address.AddressFamily is AddressFamily.InterNetwork,
            IpMode.Ipv6 => address.AddressFamily is AddressFamily.InterNetworkV6,
            _ => throw new InvalidOperationException($"Unsupported IpMode value '{mode}'.")
        };

        return ValueTask.FromResult(isValid ? ValidationRuleResult.Success() : ValidationRuleResult.Failure(GetMessageKey()));
    }

    /// <summary>
    /// Resolves the validation message key for the configured mode.
    /// </summary>
    ///
    /// <returns>The validation message key.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private string GetMessageKey() => mode switch
    {
        IpMode.Ipv4 => "validation.ip.ipv4",
        IpMode.Ipv6 => "validation.ip.ipv6",
        IpMode.Any => "validation.ip",
        _ => throw new InvalidOperationException($"Unsupported IpMode value '{mode}'.")
    };

    /// <summary>
    /// Determines whether text is an IPv4 address in four dot-separated decimal parts, such as <c>127.0.0.1</c>.
    /// </summary>
    ///
    /// <param name="text">The text to inspect.</param>
    ///
    /// <returns>
    /// <c>true</c> for four parts of one to three ASCII digits without leading zeros; otherwise, <c>false</c>, also for short
    /// forms such as <c>127.1</c>.
    /// </returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool IsDottedQuad(string text)
    {
        string[] parts = text.Split('.');

        return parts.Length is 4
               && parts.All(part => part.Length is >= 1 and <= 3
                                    && part.All(char.IsAsciiDigit)
                                    && (part.Length is 1 || part[0] is not '0'));
    }
}
