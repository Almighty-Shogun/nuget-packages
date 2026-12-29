namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Defines IP address validation modes.
/// </summary>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal enum IpMode
{
    /// <summary>
    /// Allows either IPv4 or IPv6 addresses.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    Any,

    /// <summary>
    /// Requires an IPv4 address.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    Ipv4,

    /// <summary>
    /// Requires an IPv6 address.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    Ipv6
}
