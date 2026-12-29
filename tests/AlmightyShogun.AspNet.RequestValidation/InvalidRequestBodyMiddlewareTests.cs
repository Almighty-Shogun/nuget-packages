using System.Net;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class InvalidRequestBodyMiddlewareTests
{
    private const string _multipartBody = "--b\r\nContent-Disposition: form-data; name=\"name\"\r\n\r\nab\r\n--b--\r\n";

    [Theory]
    [InlineData("""{"count":"abc"}""", "count")]
    [InlineData("""{"items":[{"quantity":"x"}]}""", "items[0].quantity")]
    [InlineData("""{"display_name":5}""", "display_name")]
    [InlineData("""{"Count":"abc"}""", "Count")]
    [InlineData("""{"count":12""", "count")]
    public async Task InvokeAsync_WhenAMinimalApiBodyFailsAtAProperty_Returns422KeyedByThePathAsWritten(string json, string field)
    {
        await using TestApi api = await StartAsync();

        using HttpResponseMessage response = await api.PostAsync("/minimal/signup", json);

        ValidationErrorResponse body = await ValidationBody.Read(response);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal("http-error.422", body.ErrorDescription);
        Assert.Equal("validation.invalid", Assert.Single(body.Errors, error => error.Key == field).Value.ErrorDescription);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("[1, 2]")]
    public async Task InvokeAsync_WhenAMinimalApiBodyIsNotReadable_Returns422InvalidBody(string json)
    {
        await using TestApi api = await StartAsync();

        using HttpResponseMessage response = await api.PostAsync("/minimal/signup", json);

        await AssertBody(response, HttpStatusCode.UnprocessableEntity, "validation_error", "validation.invalid-body");
    }

    [Fact]
    public async Task InvokeAsync_WhenARequiredMinimalApiBodyIsMissing_Returns422InvalidBody()
    {
        await using TestApi api = await StartAsync();

        using HttpResponseMessage response = await api.PostAsync("/minimal/signup", null);

        await AssertBody(response, HttpStatusCode.UnprocessableEntity, "validation_error", "validation.invalid-body");
    }

    [Fact]
    public async Task InvokeAsync_WhenAMinimalApiBodyIsALiteralNull_Returns400()
    {
        await using TestApi api = await StartAsync();

        using HttpResponseMessage response = await api.PostAsync("/minimal/signup", "null");

        await AssertBody(response, HttpStatusCode.BadRequest, "bad_request", "http-error.400");
    }

    [Theory]
    [InlineData("/minimal/query?count=abc")]
    [InlineData("/minimal/query")]
    public async Task InvokeAsync_WhenAMinimalApiQueryValueCannotBeBound_Returns400(string url)
    {
        await using TestApi api = await StartAsync();

        using HttpResponseMessage response = await api.GetAsync(url);

        await AssertBody(response, HttpStatusCode.BadRequest, "bad_request", "http-error.400");
    }

    [Fact]
    public async Task InvokeAsync_WhenAMinimalApiBodyHasAnUnsupportedContentType_RewritesTheFramework415()
    {
        await using TestApi api = await StartAsync();

        using HttpResponseMessage response = await api.PostAsync("/minimal/signup", "{}", "text/plain");

        await AssertBody(response, HttpStatusCode.UnsupportedMediaType, "unsupported_media_type", "http-error.415");
    }

    [Fact]
    public async Task InvokeAsync_WhenAMinimalApiJsonBodyHasNoContentType_Returns415FromTheBindingException()
    {
        await using TestApi api = await StartAsync();

        using HttpResponseMessage response = await api.PostAsync("/minimal/signup", """{"email":"a@b.c"}""", null);

        await AssertBody(response, HttpStatusCode.UnsupportedMediaType, "unsupported_media_type", "http-error.415");
    }

    [Theory]
    [InlineData("application/json")]
    [InlineData("text/plain")]
    [InlineData("not a media type")]
    [InlineData(null)]
    public async Task InvokeAsync_WhenAMinimalApiFormGetsABodyWithoutAFormContentType_Returns415(string? contentType)
    {
        await using TestApi api = await StartAsync();

        using HttpResponseMessage response = await api.PostAsync("/minimal/form", """{"name":"ab"}""", contentType);

        await AssertBody(response, HttpStatusCode.UnsupportedMediaType, "unsupported_media_type", "http-error.415");
    }

    [Theory]
    [InlineData("/minimal/form", null, null)]
    [InlineData("/minimal/form", "", null)]
    [InlineData("/minimal/form", "", "multipart/form-data; boundary=b")]
    [InlineData("/minimal/form", "", "application/x-www-form-urlencoded")]
    [InlineData("/minimal/form-optional", null, null)]
    [InlineData("/minimal/form-optional", "", "multipart/form-data; boundary=b")]
    [InlineData("/minimal/form-defaulted", null, null)]
    [InlineData("/minimal/form-defaulted", "", "application/x-www-form-urlencoded")]
    [InlineData("/minimal/file", null, null)]
    [InlineData("/minimal/file", "", "multipart/form-data; boundary=b")]
    [InlineData("/minimal/file-optional", null, null)]
    [InlineData("/minimal/file-optional", "", "multipart/form-data; boundary=b")]
    public async Task InvokeAsync_WhenAMinimalApiFormGetsNoBody_Returns422InvalidBody(string url, string? body, string? contentType)
    {
        await using TestApi api = await StartAsync();

        using HttpResponseMessage response = await api.PostAsync(url, body, contentType);

        await AssertBody(response, HttpStatusCode.UnprocessableEntity, "validation_error", "validation.invalid-body");
    }

    [Fact]
    public async Task InvokeAsync_WhenAMinimalApiMultipartBodyHasNoBoundary_Returns422InvalidBody()
    {
        await using TestApi api = await StartAsync();

        using HttpResponseMessage response = await api.PostAsync("/minimal/form", _multipartBody, "multipart/form-data");

        await AssertBody(response, HttpStatusCode.UnprocessableEntity, "validation_error", "validation.invalid-body");
    }

    [Fact]
    public async Task InvokeAsync_WhenAMinimalApiMultipartBodyEndsBeforeItsBoundary_LeavesTheBare400()
    {
        await using TestApi api = await StartAsync();

        using HttpResponseMessage response = await api.PostAsync(
            "/minimal/form",
            "--b\r\nContent-Disposition: form-data; name=\"name\"\r\n\r\nvalue",
            "multipart/form-data; boundary=b"
        );

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("", await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task InvokeAsync_WhenAMinimalApiFormFieldCannotBeConverted_Returns400()
    {
        await using TestApi api = await StartAsync();

        using HttpResponseMessage response = await api.PostAsync("/minimal/form-count", "count=abc", "application/x-www-form-urlencoded");

        await AssertBody(response, HttpStatusCode.BadRequest, "bad_request", "http-error.400");
    }

    [Fact]
    public async Task InvokeAsync_WhenAMinimalApiHeaderValueCannotBeBound_Returns400()
    {
        await using TestApi api = await StartAsync();

        using HttpRequestMessage request = new(HttpMethod.Get, "/minimal/header");

        request.Headers.Add("X-Count", "abc");

        using HttpResponseMessage response = await api.SendAsync(request);

        await AssertBody(response, HttpStatusCode.BadRequest, "bad_request", "http-error.400");
    }

    [Fact]
    public async Task InvokeAsync_WhenTheDeclaredLengthIsOverTheLimit_Returns413OnAMinimalApi()
    {
        await using TestApi api = await StartAsync(20);

        using HttpResponseMessage response = await api.PostAsync("/minimal/signup", """{"email":"someone@example.com"}""");

        await AssertBody(response, HttpStatusCode.RequestEntityTooLarge, "payload_too_large", "http-error.413");
    }

    [Fact]
    public async Task InvokeAsync_WhenTheDeclaredLengthIsOverTheLimit_Returns413OnAController()
    {
        await using TestApi api = await StartAsync(20);

        using HttpResponseMessage response = await api.PostAsync("/mvc/signup", """{"email":"someone@example.com"}""");

        await AssertBody(response, HttpStatusCode.RequestEntityTooLarge, "payload_too_large", "http-error.413");
    }

    [Fact]
    public async Task InvokeAsync_WhenTheBodyIsWithinTheLimit_RunsTheEndpoint()
    {
        await using TestApi api = await StartAsync(1000);

        using HttpResponseMessage response = await api.PostAsync("/minimal/signup", """{"email":"someone@example.com"}""");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Theory]
    [InlineData("/minimal/own-413", HttpStatusCode.RequestEntityTooLarge)]
    [InlineData("/minimal/own-415", HttpStatusCode.UnsupportedMediaType)]
    [InlineData("/minimal/own-413-with-body", HttpStatusCode.RequestEntityTooLarge)]
    [InlineData("/mvc/own-413", HttpStatusCode.RequestEntityTooLarge)]
    public async Task InvokeAsync_WhenTheAppReturnsItsOwn413Or415_LeavesItAsItIs(string url, HttpStatusCode statusCode)
    {
        await using TestApi api = await StartAsync(1000);

        using HttpResponseMessage response = await api.PostAsync(url, "{}");

        Assert.Equal(statusCode, response.StatusCode);
        Assert.DoesNotContain("http-error.", await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task InvokeAsync_WhenTheEndpointThrowsABadRequestAfterRulesPassed_Returns400BadRequest()
    {
        await using TestApi api = await StartAsync();

        using HttpResponseMessage response = await api.PostAsync("/minimal/throws-400", """{"name":"ok"}""");

        await AssertBody(response, HttpStatusCode.BadRequest, "bad_request", "http-error.400");
    }

    [Theory]
    [InlineData(StatusCodes.Status400BadRequest)]
    [InlineData(StatusCodes.Status413PayloadTooLarge)]
    [InlineData(StatusCodes.Status415UnsupportedMediaType)]
    public async Task InvokeAsync_WhenWritingA400413Or415_UsesTheErrorNameCoreWritesForTheBareStatus(int statusCode)
    {
        await using TestApi api = await TestApi.StartAsync(new TestApiOptions
        {
            UseHttpErrorResponses = true,
            UseAspNetValidation = false,
            MapEndpoints = endpoints => endpoints.MapGet("/bare/{status:int}", (int status) => Results.StatusCode(status))
        });

        using HttpResponseMessage response = await api.GetAsync($"/bare/{statusCode}");

        string coreError = (await ValidationBody.ReadHttpError(response)).Error;
        string validationError = statusCode is StatusCodes.Status400BadRequest
            ? ValidationErrorResponseFactory.Create(new EchoMessageResolver(), "http-error.400", statusCode).Error
            : ValidationErrorResponseFactory.CreateInvalidBody(new EchoMessageResolver(), statusCode).Error;

        Assert.Equal(statusCode, (int)response.StatusCode);
        Assert.Equal(coreError, validationError);
    }

    [Fact]
    public async Task InvokeAsync_WhenCoreErrorResponsesAreUsedToo_KeepsThisPackagesBody()
    {
        await using TestApi api = await TestApi.StartAsync(new TestApiOptions { UseHttpErrorResponses = true, MapEndpoints = Map });

        using HttpResponseMessage response = await api.PostAsync("/minimal/signup", "{}", "text/plain");

        await AssertBody(response, HttpStatusCode.UnsupportedMediaType, "unsupported_media_type", "http-error.415");
    }

    [Fact]
    public async Task InvokeAsync_WhenTheMessageResolverIsScoped_ResolvesItPerRequest()
    {
        await using TestApi api = await TestApi.StartAsync(new TestApiOptions { ScopedMessageResolver = true, MapEndpoints = Map });

        using HttpResponseMessage invalid = await api.PostAsync("/minimal/signup", "not json");
        using HttpResponseMessage failed = await api.PostAsync("/minimal/signup", "{}");

        await AssertBody(invalid, HttpStatusCode.UnprocessableEntity, "validation_error", "validation.invalid-body");
        Assert.Equal("validation.required", (await ValidationBody.Read(failed)).Errors["email"].ErrorDescription);
    }

    [Fact]
    public async Task InvokeAsync_WhenTheMiddlewareIsNotUsed_LeavesTheFrameworkResponse()
    {
        await using TestApi api = await TestApi.StartAsync(new TestApiOptions { UseAspNetValidation = false, MapEndpoints = Map });

        using HttpResponseMessage response = await api.PostAsync("/minimal/signup", "{}", "text/plain");

        Assert.Equal(HttpStatusCode.UnsupportedMediaType, response.StatusCode);
        Assert.Equal("", await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    private static async Task AssertBody(
        HttpResponseMessage response,
        HttpStatusCode statusCode,
        string error,
        string description
    )
    {
        ValidationErrorResponse body = await ValidationBody.Read(response);

        Assert.Equal(statusCode, response.StatusCode);
        Assert.Equal((int)statusCode, body.Code);
        Assert.Equal(error, body.Error);
        Assert.Equal(description, body.ErrorDescription);
        Assert.Empty(body.Errors);
    }

    private static Task<TestApi> StartAsync(long? maxRequestBodySize = null) => TestApi.StartAsync(new TestApiOptions
    {
        Controllers = true,
        MaxRequestBodySize = maxRequestBodySize,
        MapEndpoints = Map
    });

    private static void Map(IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/minimal/signup", (PipelineSignupRequest request) => Results.Ok("ok")).UseAspNetValidation();
        endpoints.MapGet("/minimal/query", (int count) => Results.Ok(count)).UseAspNetValidation();
        endpoints.MapGet("/minimal/header", ([FromHeader(Name = "X-Count")] int count) => Results.Ok(count)).UseAspNetValidation();
        endpoints
            .MapPost("/minimal/form", ([FromForm] PipelineFluentRequest request) => Results.Ok("ok"))
            .DisableAntiforgery()
            .UseAspNetValidation();
        endpoints
            .MapPost("/minimal/form-optional", ([FromForm] PipelineFluentRequest? request) => Results.Ok("ok"))
            .DisableAntiforgery()
            .UseAspNetValidation();
        endpoints
            .MapPost("/minimal/form-defaulted", ([FromForm] int count = 3) => Results.Ok(count))
            .DisableAntiforgery()
            .UseAspNetValidation();
        endpoints.MapPost("/minimal/file", (IFormFile file) => Results.Ok("ok")).DisableAntiforgery().UseAspNetValidation();
        endpoints.MapPost("/minimal/file-optional", (IFormFile? file) => Results.Ok("ok")).DisableAntiforgery().UseAspNetValidation();
        endpoints
            .MapPost("/minimal/form-count", ([FromForm] int count) => Results.Ok(count))
            .DisableAntiforgery()
            .UseAspNetValidation();
        endpoints.MapPost("/minimal/own-413", () => Results.StatusCode(StatusCodes.Status413PayloadTooLarge));
        endpoints.MapPost("/minimal/own-415", () => Results.StatusCode(StatusCodes.Status415UnsupportedMediaType));
        endpoints
            .MapPost("/minimal/throws-400", (PipelineFluentRequest request) => Throw(StatusCodes.Status400BadRequest))
            .UseAspNetValidation();
        endpoints.MapPost(
            "/minimal/own-413-with-body",
            (PipelineFluentRequest request) => Results.StatusCode(StatusCodes.Status413PayloadTooLarge)
        );
    }

    private static IResult Throw(int statusCode) => throw new BadHttpRequestException("Rejected after validation.", statusCode);
}
