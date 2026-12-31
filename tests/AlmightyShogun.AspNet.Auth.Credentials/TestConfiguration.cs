using Microsoft.Extensions.Configuration;

namespace AlmightyShogun.AspNet.Auth.Credentials.Tests;

public static class TestConfiguration
{
    public const int PeriodSeconds = 120;

    public const string DefaultApp = "api";

    public const string Issuer = "https://auth.example.com";

    public const string Secret = "a-test-secret-that-is-at-least-32-bytes-long";

    // Starts from a valid Auth section and the longest TOTP step; an override with a null value removes the key.
    public static IConfiguration Create(IReadOnlyDictionary<string, string?>? overrides = null)
    {
        Dictionary<string, string?> values = new()
        {
            ["Auth:Issuer"] = Issuer,
            ["Auth:Secret"] = Secret,
            ["Auth:DefaultApp"] = DefaultApp,
            ["AuthCredentials:TwoFactor:PeriodSeconds"] = PeriodSeconds.ToString()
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

    public static Dictionary<string, string?> Lockout(int maxFailedAttempts = 3, int durationMinutes = 15) => new()
    {
        ["AuthCredentials:Lockout:Enabled"] = "true",
        ["AuthCredentials:Lockout:MaxFailedAttempts"] = maxFailedAttempts.ToString(),
        ["AuthCredentials:Lockout:DurationMinutes"] = durationMinutes.ToString()
    };

    // Two applications on their own hosts, so sessions and challenges are scoped to an application.
    public static Dictionary<string, string?> Scoped() => new()
    {
        ["Auth:DefaultApp"] = null,
        ["Auth:Hosts:app.example.com"] = "app",
        ["Auth:Hosts:admin.example.com"] = "admin"
    };
}
