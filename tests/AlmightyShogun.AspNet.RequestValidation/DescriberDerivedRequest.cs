namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class DescriberDerivedRequest : DescriberBaseRequest
{
    [Max(10)]
    public new string? Name { get; init; }
}
