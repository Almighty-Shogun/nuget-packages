# ComparisonTarget

Defines how the date comparison attributes [`After`](../validation-rules/dates#after), [`AfterOrEqual`](../validation-rules/dates#afterorequal), [`Before`](../validation-rules/dates#before), [`BeforeOrEqual`](../validation-rules/dates#beforeorequal), and [`DateEquals`](../validation-rules/dates#dateequals) read their target. `Value`, the default, takes the target as a literal date; `Field` takes it as the name of another request property.

## Usage

```csharp
using AlmightyShogun.AspNet.RequestValidation;

public sealed class ScheduleEventRequest
{
    [Before("EndsAt", ComparisonTarget.Field)]
    public DateTimeOffset? StartsAt { get; init; }

    public DateTimeOffset? EndsAt { get; init; }
}
```

## Members

| Member | Description |
|---|---|
| `Value` | The target is a literal date, parsed with the invariant culture when the rules are built. |
| `Field` | The target is the name of another request property, matched against its declared or JSON name, case-insensitively. |

## Type signature

```csharp
public enum ComparisonTarget
{
    Value,
    Field
}
```
