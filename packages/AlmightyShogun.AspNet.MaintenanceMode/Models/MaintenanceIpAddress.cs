using System.Net;
using System.Net.Sockets;
using System.Diagnostics.CodeAnalysis;

namespace AlmightyShogun.AspNet.MaintenanceMode;

/// <summary>
/// Parses allowed IP address entries for comparison.
/// </summary>
///
/// <author>Almighty-Shogun</author>
/// <since>Unreleased</since>
internal static class MaintenanceIpAddress
{
    /// <summary>
    /// Parses a single IP address, mapping an IPv4-mapped IPv6 address to IPv4.
    /// </summary>
    ///
    /// <param name="entry">The entry to parse; CIDR ranges, non-canonical IPv4 forms and unresolved IPv6 scopes are rejected.</param>
    /// <param name="address">The parsed address, or null if the entry is invalid.</param>
    ///
    /// <returns>True if the entry is a single IP address; otherwise, false.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    public static bool TryParse([NotNullWhen(true)] string? entry, [NotNullWhen(true)] out IPAddress? address)
    {
        if (!IPAddress.TryParse(entry, out address))
            return false;

        // ReSharper disable once SwitchStatementMissingSomeEnumCasesNoDefault
        switch (address.AddressFamily)
        {
            // Shorthand, octal and hexadecimal IPv4 forms ("10.1", "010.0.0.1") parse to another host than they appear to name.
            case AddressFamily.InterNetwork when address.ToString() != entry:
            // A scope that does not resolve, such as an unknown interface name, parses to scope 0 and would match every scope.
            case AddressFamily.InterNetworkV6 when address.ScopeId is 0 && entry.Contains('%'):
                address = null;

                return false;
        }

        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }

        return true;
    }

    /// <summary>
    /// Finds the entries that <see cref="TryParse"/> rejects.
    /// </summary>
    ///
    /// <param name="entries">The entries to check.</param>
    ///
    /// <returns>The invalid entries, in their original order.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    public static IReadOnlyList<string?> FindInvalid(IEnumerable<string?> entries) => [.. entries.Where(entry => !TryParse(entry, out _))];

    /// <summary>
    /// Formats entries as a quoted, comma-separated list for messages.
    /// </summary>
    ///
    /// <param name="entries">The entries to format.</param>
    ///
    /// <returns>The formatted list.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    public static string Describe(IEnumerable<string?> entries) => string.Join(", ", entries.Select(entry => $"'{entry}'"));
}
