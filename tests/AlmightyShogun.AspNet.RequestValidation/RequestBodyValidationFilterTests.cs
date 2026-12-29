using System.Net;
using System.Net.Http.Headers;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;

namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class RequestBodyValidationFilterTests
{
    [Theory]
    [InlineData("text/plain")]
    [InlineData("application/xml")]
    [InlineData("not a media type")]
    public async Task OnResourceExecutionAsync_WhenTheContentTypeIsUnsupported_Returns415(string contentType)
    {
        await using TestApi api = await StartAsync();

        using HttpResponseMessage response = await api.PostAsync("/mvc/signup", """{"email":"a@b.c"}""", contentType);

        await AssertInvalidBody(response, HttpStatusCode.UnsupportedMediaType, "unsupported_media_type", "http-error.415");
    }

    [Fact]
    public async Task OnResourceExecutionAsync_WhenABodyHasNoContentType_Returns415()
    {
        await using TestApi api = await StartAsync();

        using HttpResponseMessage response = await api.PostAsync("/mvc/signup", """{"email":"a@b.c"}""", null);

        await AssertInvalidBody(response, HttpStatusCode.UnsupportedMediaType, "unsupported_media_type", "http-error.415");
    }

    [Theory]
    [InlineData("application/json; charset=utf-8")]
    [InlineData("application/problem+json")]
    [InlineData("text/json")]
    public async Task OnResourceExecutionAsync_WhenAFormatterReadsTheContentType_RunsTheAction(string contentType)
    {
        await using TestApi api = await StartAsync();

        using HttpResponseMessage response = await api.PostAsync("/mvc/signup", """{"email":"a@b.c"}""", contentType);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task OnResourceExecutionAsync_WhenTheBodyIsEmpty_Returns422InvalidBody()
    {
        await using TestApi api = await StartAsync();

        using HttpResponseMessage response = await api.PostAsync("/mvc/signup", "");

        await AssertInvalidBody(response, HttpStatusCode.UnprocessableEntity, "validation_error", "validation.invalid-body");
    }

    [Fact]
    public async Task OnResourceExecutionAsync_WhenTheBodyIsMissing_Returns422InvalidBody()
    {
        await using TestApi api = await StartAsync();

        using HttpResponseMessage response = await api.PostAsync("/mvc/signup", null);

        await AssertInvalidBody(response, HttpStatusCode.UnprocessableEntity, "validation_error", "validation.invalid-body");
    }

    [Fact]
    public async Task OnResourceExecutionAsync_WhenTheBodyParameterAllowsAnEmptyBody_RunsTheAction()
    {
        await using TestApi api = await StartAsync();

        using HttpResponseMessage response = await api.PostAsync("/mvc/optional", "");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("empty", await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task OnResourceExecutionAsync_WhenMvcAllowsEmptyBodies_RunsTheAction()
    {
        await using TestApi api = await TestApi.StartAsync(new TestApiOptions
        {
            Controllers = true,
            ConfigureServices = services => services.Configure<MvcOptions>(options =>
                options.AllowEmptyInputInBodyModelBinding = true)
        });

        using HttpResponseMessage response = await api.PostAsync("/mvc/signup", "");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task OnResourceExecutionAsync_WhenTheActionHasNoBodyParameter_IgnoresTheContentType()
    {
        await using TestApi api = await StartAsync();

        using HttpRequestMessage request = new(HttpMethod.Get, "/mvc/query?count=3");

        request.Content = new StringContent("text", new MediaTypeHeaderValue("text/plain"));

        using HttpResponseMessage response = await api.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Theory]
    [InlineData("application/json")]
    [InlineData("text/plain")]
    [InlineData("not a media type")]
    [InlineData(null)]
    public async Task OnResourceExecutionAsync_WhenAFormActionGetsABodyWithoutAFormContentType_Returns415(string? contentType)
    {
        await using TestApi api = await StartAsync();

        using HttpResponseMessage response = await api.PostAsync("/mvc/form", """{"name":"ab"}""", contentType);

        await AssertInvalidBody(response, HttpStatusCode.UnsupportedMediaType, "unsupported_media_type", "http-error.415");
    }

    [Theory]
    [InlineData("name=ab", "application/x-www-form-urlencoded")]
    [InlineData("--b\r\nContent-Disposition: form-data; name=\"name\"\r\n\r\nab\r\n--b--\r\n", "multipart/form-data; boundary=b")]
    public async Task OnResourceExecutionAsync_WhenAFormActionGetsAFormBody_RunsTheAction(string body, string contentType)
    {
        await using TestApi api = await StartAsync();

        using HttpResponseMessage response = await api.PostAsync("/mvc/form", body, contentType);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Theory]
    [InlineData("/mvc/form", null, null)]
    [InlineData("/mvc/form", "", null)]
    [InlineData("/mvc/form", "", "multipart/form-data; boundary=b")]
    [InlineData("/mvc/form", "", "application/x-www-form-urlencoded")]
    [InlineData("/mvc/form-optional", null, null)]
    [InlineData("/mvc/form-optional", "", "multipart/form-data; boundary=b")]
    [InlineData("/mvc/form-defaulted", null, null)]
    [InlineData("/mvc/form-defaulted", "", "application/x-www-form-urlencoded")]
    [InlineData("/mvc/file", null, null)]
    [InlineData("/mvc/file", "", "multipart/form-data; boundary=b")]
    [InlineData("/mvc/file-optional", null, null)]
    [InlineData("/mvc/file-optional", "", "multipart/form-data; boundary=b")]
    public async Task OnResourceExecutionAsync_WhenAFormActionGetsNoBody_Returns422InvalidBody(
        string url,
        string? body,
        string? contentType)
    {
        await using TestApi api = await StartAsync();

        using HttpResponseMessage response = await api.PostAsync(url, body, contentType);

        await AssertInvalidBody(response, HttpStatusCode.UnprocessableEntity, "validation_error", "validation.invalid-body");
    }

    [Fact]
    public async Task OnResourceExecutionAsync_WhenAFileActionGetsAMultipartBody_RunsTheAction()
    {
        await using TestApi api = await StartAsync();

        using HttpResponseMessage response = await api.PostAsync(
            "/mvc/file",
            "--b\r\nContent-Disposition: form-data; name=\"file\"; filename=\"a.txt\"\r\n"
            + "Content-Type: text/plain\r\n\r\nab\r\n--b--\r\n",
            "multipart/form-data; boundary=b"
        );

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task OnResourceExecutionAsync_WhenTheMessageResolverIsScoped_ResolvesItPerRequest()
    {
        await using TestApi api = await StartAsync(true);

        using HttpResponseMessage response = await api.PostAsync("/mvc/signup", "{}", "text/plain");

        await AssertInvalidBody(response, HttpStatusCode.UnsupportedMediaType, "unsupported_media_type", "http-error.415");
    }

    private static async Task AssertInvalidBody(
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

    private static Task<TestApi> StartAsync(bool scopedMessageResolver = false)
        => TestApi.StartAsync(new TestApiOptions { Controllers = true, ScopedMessageResolver = scopedMessageResolver });
}
