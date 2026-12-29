using System.Net;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;

namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class ModelStateValidationResponseFactoryTests
{
    [Theory]
    [InlineData("""{"count":"abc"}""", "count")]
    [InlineData("""{"Count":"abc"}""", "Count")]
    [InlineData("""{"items":[{"quantity":"x"}]}""", "items[0].quantity")]
    [InlineData("""{"display_name":5}""", "display_name")]
    public async Task Create_WhenTheJsonFailsAtAProperty_Returns422KeyedByThePathAsWritten(string json, string field)
    {
        await using TestApi api = await StartAsync();

        using HttpResponseMessage response = await api.PostAsync("/mvc/signup", json);

        ValidationErrorResponse body = await ValidationBody.Read(response);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal("http-error.422", body.ErrorDescription);
        Assert.Equal("validation.invalid", Assert.Single(body.Errors).Value.ErrorDescription);
        Assert.Equal(field, Assert.Single(body.Errors).Key);
    }

    [Fact]
    public async Task Create_WhenFormatterExceptionMessagesAreHidden_ReportsValidationJson()
    {
        await using TestApi api = await TestApi.StartAsync(new TestApiOptions
        {
            Controllers = true,
            ConfigureServices = services => services.Configure<JsonOptions>(options => options.AllowInputFormatterExceptionMessages = false)
        });

        using HttpResponseMessage response = await api.PostAsync("/mvc/signup", """{"count":"abc"}""");

        Assert.Equal("validation.json", (await ValidationBody.Read(response)).Errors["count"].ErrorDescription);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("null")]
    [InlineData("{")]
    [InlineData("[1]")]
    public async Task Create_WhenTheBodyCannotBeReadAtAll_Returns422InvalidBody(string json)
    {
        await using TestApi api = await StartAsync();

        using HttpResponseMessage response = await api.PostAsync("/mvc/signup", json);

        ValidationErrorResponse body = await ValidationBody.Read(response);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal(422, body.Code);
        Assert.Equal("validation.invalid-body", body.ErrorDescription);
        Assert.Empty(body.Errors);
    }

    [Fact]
    public async Task Create_WhenAMultipartBodyEndsBeforeItsBoundary_Returns422InvalidBody()
    {
        await using TestApi api = await StartAsync();

        using HttpResponseMessage response = await api.PostAsync(
            "/mvc/form",
            "--b\r\nContent-Disposition: form-data; name=\"name\"\r\n\r\nvalue",
            "multipart/form-data; boundary=b"
        );

        ValidationErrorResponse body = await ValidationBody.Read(response);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal("validation.invalid-body", body.ErrorDescription);
    }

    [Fact]
    public async Task Create_WhenAFormBodyIsOverTheDeclaredLimit_Returns413()
    {
        await using TestApi api = await TestApi.StartAsync(new TestApiOptions { Controllers = true, MaxRequestBodySize = 5 });

        using HttpResponseMessage response = await api.PostAsync("/mvc/form", "name=someone", "application/x-www-form-urlencoded");

        ValidationErrorResponse body = await ValidationBody.Read(response);

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
        Assert.Equal(413, body.Code);
        Assert.Equal("payload_too_large", body.Error);
        Assert.Equal("http-error.413", body.ErrorDescription);
        Assert.Empty(body.Errors);
    }

    [Fact]
    public async Task Create_WhenAQueryValueCannotBeBound_ReportsAFieldError()
    {
        await using TestApi api = await StartAsync();

        using HttpResponseMessage response = await api.GetAsync("/mvc/query?count=abc");

        ValidationErrorResponse body = await ValidationBody.Read(response);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal("validation.invalid", body.Errors["count"].ErrorDescription);
    }

    [Fact]
    public async Task Create_WhenTheAppConfiguredItsOwnFactory_LeavesTheResponseToIt()
    {
        await using TestApi api = await TestApi.StartAsync(new TestApiOptions
        {
            Controllers = true,
            ConfigureServices = services => services.AddControllers().ConfigureApiBehaviorOptions(options =>
                options.InvalidModelStateResponseFactory = _ => new StatusCodeResult(PipelineCustomFactoryResult.StatusCode))
        });

        using HttpResponseMessage response = await api.PostAsync("/mvc/signup", """{"count":"abc"}""");

        Assert.Equal(PipelineCustomFactoryResult.StatusCode, (int)response.StatusCode);
    }

    [Fact]
    public async Task Create_WhenTheMessageResolverIsScoped_ResolvesItFromTheRequest()
    {
        await using TestApi api = await TestApi.StartAsync(new TestApiOptions { Controllers = true, ScopedMessageResolver = true });

        using HttpResponseMessage response = await api.PostAsync("/mvc/signup", """{"count":"abc"}""");

        Assert.Equal("validation.invalid", (await ValidationBody.Read(response)).Errors["count"].ErrorDescription);
    }

    private static Task<TestApi> StartAsync() => TestApi.StartAsync(new TestApiOptions { Controllers = true });
}
