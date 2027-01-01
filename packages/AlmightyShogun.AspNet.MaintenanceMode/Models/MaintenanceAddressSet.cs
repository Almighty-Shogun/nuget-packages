using System.Net;
using System.Net.Sockets;

namespace AlmightyShogun.AspNet.MaintenanceMode;

/// <summary>
/// Represents a set of allowed IP addresses that honors IPv6 scope IDs.
/// </summary>
///
/// <remarks>
/// An IPv6 entry without a scope ID matches the address with any scope ID; an entry with one matches only that scope ID.
/// </remarks>
///
/// <author>Almighty-Shogun</author>
/// <since>Unreleased</since>
internal sealed class MaintenanceAddressSet
{
    /// <summary>
    /// An empty set.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    public static MaintenanceAddressSet Empty { get; } = new([]);

    /// <summary>
    /// The IPv6 entries with a scope ID.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private readonly HashSet<IPAddress> _scoped = [];

    /// <summary>
    /// The IPv4 entries and the IPv6 entries without a scope ID.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private readonly HashSet<IPAddress> _unscoped = [];

    /// <summary>
    /// Initializes a new instance of the <see cref="MaintenanceAddressSet"/> class.
    /// </summary>
    ///
    /// <param name="entries">The IP address entries; entries that <see cref="MaintenanceIpAddress.TryParse"/> rejects are skipped.</param>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    public MaintenanceAddressSet(IEnumerable<string?> entries)
    {
        foreach (string? entry in entries)
        {
            if (!MaintenanceIpAddress.TryParse(entry, out IPAddress? address)) continue;

            if (address.AddressFamily is AddressFamily.InterNetworkV6 && address.ScopeId is not 0)
            {
                _scoped.Add(address);
            }
            else
            {
                _unscoped.Add(address);
            }
        }
    }

    /// <summary>
    /// Determines whether the set allows an address.
    /// </summary>
    ///
    /// <param name="address">The address to check; an IPv4-mapped IPv6 address is compared as IPv4.</param>
    ///
    /// <returns><c>true</c> if an entry matches the address; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    public bool Contains(IPAddress address)
    {
        if (_scoped.Count is 0 && _unscoped.Count is 0)
            return false;

        IPAddress candidate = address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address;

        if (candidate.AddressFamily is not AddressFamily.InterNetworkV6)
            return _unscoped.Contains(candidate);

        // An entry without a scope matches the address on every interface; a scoped entry matches only its own scope.
        return _scoped.Contains(candidate) || _unscoped.Contains(new IPAddress(candidate.GetAddressBytes()));
    }
}
