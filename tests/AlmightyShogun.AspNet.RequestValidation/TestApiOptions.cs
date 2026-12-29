using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class TestApiOptions
{
    public bool Controllers { get; init; }

    public string? ContentRoot { get; init; }

    public Type[] Validators { get; init; } = [];

    public long? MaxRequestBodySize { get; init; }

    public bool UseAspNetValidation { get; init; } = true;

    public bool ScopedMessageResolver { get; init; }

    public bool UseMessageLocalization { get; init; }

    public bool UseHttpErrorResponses { get; init; }

    public Action<IEndpointRouteBuilder>? MapEndpoints { get; init; }

    public Action<IServiceCollection>? ConfigureServices { get; init; }

    public Action<IServiceCollection>? ConfigureServicesBeforeValidation { get; init; }
}
