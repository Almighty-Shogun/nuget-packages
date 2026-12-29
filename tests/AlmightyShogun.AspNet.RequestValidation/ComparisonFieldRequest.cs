namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class ComparisonFieldRequest
{
    public string? Email { get; init; }

    [SameAs("Email")]
    public string? EmailCopy { get; init; }

    [Different("Email")]
    public string? BackupEmail { get; init; }
}
