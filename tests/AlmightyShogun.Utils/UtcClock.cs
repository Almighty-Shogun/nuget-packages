namespace AlmightyShogun.Utils.Tests;

public sealed class UtcClock : Clock
{
    public override DateTimeOffset Now => DateTimeOffset.UtcNow;
}
