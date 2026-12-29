using System.Net;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class EndpointValidationFilterTests
{
    [Fact]
    public async Task InvokeAsync_WhenEveryArgumentIsValid_RunsTheHandler()
    {
        await using TestApi api = await StartAsync();

        using HttpResponseMessage response = await api.PostAsync("/minimal/signup?count=1", """{"email":"a@b.c","display_name":"abc"}""");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task InvokeAsync_WhenRulesFail_Returns422WithTheValidationShape()
    {
        await using TestApi api = await StartAsync();

        using HttpResponseMessage response = await api.PostAsync("/minimal/signup?count=1", """{"display_name":"ab"}""");

        ValidationErrorResponse body = await ValidationBody.Read(response);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal(422, body.Code);
        Assert.Equal("validation_error", body.Error);
        Assert.Equal("http-error.422", body.ErrorDescription);
        Assert.Equal("validation.required", body.Errors["email"].ErrorDescription);
        Assert.Equal("validation.min.string(3)", body.Errors["display_name"].ErrorDescription);
    }

    [Fact]
    public async Task InvokeAsync_WhenSeveralArgumentsFail_ReportsTheFirstFailingArgumentOnly()
    {
        await using TestApi api = await StartAsync();

        using HttpResponseMessage response = await api.PostAsync("/minimal/two", """{"email":"a@b.c","display_name":"ab"}""");

        ValidationErrorResponse body = await ValidationBody.Read(response);

        Assert.Equal("name", Assert.Single(body.Errors).Key);
    }

    [Fact]
    public async Task InvokeAsync_WhenAQueryBoundArgumentFails_Returns422()
    {
        await using TestApi api = await StartAsync();

        using HttpResponseMessage response = await api.GetAsync("/minimal/query?name=toolong");

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal("validation.max.string(5)", (await ValidationBody.Read(response)).Errors["name"].ErrorDescription);
    }

    [Fact]
    public async Task InvokeAsync_WhenAnOptionalBodyIsMissing_RunsTheHandler()
    {
        await using TestApi api = await StartAsync();

        using HttpResponseMessage response = await api.PostAsync("/minimal/optional", null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task InvokeAsync_WhenTheMessageResolverIsScoped_ResolvesItPerRequest()
    {
        await using TestApi api = await StartAsync(true);

        using HttpResponseMessage response = await api.PostAsync("/minimal/signup?count=1", "{}");

        Assert.Equal("validation.required", (await ValidationBody.Read(response)).Errors["email"].ErrorDescription);
    }

    private static Task<TestApi> StartAsync(bool scopedMessageResolver = false) => TestApi.StartAsync(new TestApiOptions
    {
        ScopedMessageResolver = scopedMessageResolver,
        Validators = [typeof(PipelineFluentRequestValidator)],
        MapEndpoints = Map
    });

    private static void Map(IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/minimal/signup", (PipelineSignupRequest request, int count) => Results.Ok("ok")).UseAspNetValidation();
        endpoints.MapGet("/minimal/query", ([AsParameters] PipelineFluentRequest request) => Results.Ok("ok")).UseAspNetValidation();
        endpoints.MapPost("/minimal/optional", (PipelineSignupRequest? request) => Results.Ok("ok")).UseAspNetValidation();
        endpoints
            .MapPost("/minimal/two", ([AsParameters] PipelineFluentRequest query, PipelineSignupRequest request) => Results.Ok("ok"))
            .UseAspNetValidation();
    }
}
