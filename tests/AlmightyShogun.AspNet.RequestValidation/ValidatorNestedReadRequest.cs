namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class ValidatorNestedReadRequest
{
    public int Count { get; init; }

    public bool IsActive { get; init; }

    public PipelineItem? Item { get; init; }
}
