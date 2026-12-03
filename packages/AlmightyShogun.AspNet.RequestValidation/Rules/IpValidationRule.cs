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

        bool isValid = mode switch
        {
            IpMode.Any => true,
            IpMode.Ipv4 => address.AddressFamily == AddressFamily.InterNetwork,
            IpMode.Ipv6 => address.AddressFamily == AddressFamily.InterNetworkV6,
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
}
