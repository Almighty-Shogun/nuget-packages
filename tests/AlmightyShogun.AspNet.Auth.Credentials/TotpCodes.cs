using OtpNet;

namespace AlmightyShogun.AspNet.Auth.Credentials.Tests;

public static class TotpCodes
{
    // The code of the time step stepOffset steps from now, as an authenticator app would show it.
    public static string Code(string secret, int stepOffset = 0, int digits = 6)
    {
        Totp totp = new(Base32Encoding.ToBytes(secret), TestConfiguration.PeriodSeconds, totpSize: digits);

        return totp.ComputeTotp(DateTime.UtcNow.AddSeconds(stepOffset * TestConfiguration.PeriodSeconds));
    }

    // Waits out a time step about to end, so the previous, current and next steps a test uses stay accepted while it runs.
    public static async Task WaitForFreshStepAsync()
    {
        long seconds = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        long remaining = TestConfiguration.PeriodSeconds - seconds % TestConfiguration.PeriodSeconds;

        if (remaining <= 5)
        {
            await Task.Delay(TimeSpan.FromSeconds(remaining + 0.2), TestContext.Current.CancellationToken);
        }
    }
}
