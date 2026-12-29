namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class DateScheduleRequest
{
    public DateTimeOffset? EndsAt { get; init; }

    [Before("EndsAt", ComparisonTarget.Field)]
    public DateTimeOffset? StartsAt { get; init; }
}
