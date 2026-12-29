using Microsoft.Extensions.Configuration;

namespace AlmightyShogun.AspNet.Auth.Tests;

public static class TestConfiguration
{
    public const string DefaultApp = "api";

    public static AuthOptions Options => new()
    {
        Issuer = Issuer,
        Secret = Secret,
        DefaultApp = DefaultApp
    };

    public const string Issuer = "https://auth.example.com";

    public const string Secret = "a-test-secret-that-is-at-least-32-bytes-long";

    public static DateTimeOffset Now { get; } = new(2026, 3, 14, 15, 9, 26, TimeSpan.Zero);

    // Starts from a valid Auth section; an override with a null value removes the key.
    public static IConfiguration Create(IReadOnlyDictionary<string, string?>? overrides = null)
    {
        Dictionary<string, string?> values = new()
        {
            ["Auth:Issuer"] = Issuer,
            ["Auth:Secret"] = Secret,
            ["Auth:DefaultApp"] = DefaultApp
        };

        foreach ((string key, string? value) in overrides ?? new Dictionary<string, string?>())
        {
            if (value is null)
            {
                values.Remove(key);
            }
            else
            {
                values[key] = value;
            }
        }

        return new ConfigurationBuilder().AddInMemoryCollection(values).Build();
    }
}
