namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class PipelineFluentRequestValidator : Validator<PipelineFluentRequest>
{
    protected override void Rules() => RuleFor(request => request.Name).Required().Max(5);
}
