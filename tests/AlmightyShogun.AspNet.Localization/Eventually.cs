namespace AlmightyShogun.AspNet.Localization.Tests;

public static class Eventually
{
    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(10);

    private static readonly TimeSpan _retryInterval = TimeSpan.FromSeconds(1);

    private static readonly TimeSpan _pollInterval = TimeSpan.FromMilliseconds(50);

    // Polls instead of sleeping a fixed time, so a slow file watcher passes and a broken one fails after the timeout.
    // The retry action, when given, repeats the change in case it happened before the watcher was ready.
    public static async Task<bool> Holds(Func<bool> condition, Action? retry = null)
    {
        DateTime deadline = DateTime.UtcNow + _timeout;
        DateTime nextRetry = DateTime.UtcNow + _retryInterval;

        while (DateTime.UtcNow < deadline)
        {
            if (condition())
                return true;

            if (DateTime.UtcNow >= nextRetry)
            {
                retry?.Invoke();
                nextRetry = DateTime.UtcNow + _retryInterval;
            }

            await Task.Delay(_pollInterval, TestContext.Current.CancellationToken);
        }

        return condition();
    }
}
