using System.Net;
using System.Net.Http.Headers;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Builder;

namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class ValidationErrorResponseFactoryTests
{
    [Fact]
    public void Create_WhenGivenErrors_BuildsThe422ValidationShape()
    {
        ValidationBag errors = new();

        errors.Add("email", "validation.required");

        ValidationErrorResponse response = ValidationErrorResponseFactory.Create(new EchoMessageResolver(), errors);

        Assert.Equal(422, response.Code);
        Assert.Equal("validation_error", response.Error);
        Assert.Equal("http-error.422", response.ErrorDescription);
        Assert.Equal("validation.required", response.Errors["email"].ErrorDescription);
    }

    [Theory]
    [InlineData(400, 422, "validation_error", "validation.invalid-body")]
    [InlineData(413, 413, "payload_too_large", "http-error.413")]
    [InlineData(415, 415, "unsupported_media_type", "http-error.415")]
    public void CreateInvalidBody_WhenGivenAStatus_KeepsOnly413And415WithTheirErrorNames(
        int statusCode,
        int code,
        string error,
        string description
    )
    {
        ValidationErrorResponse response = ValidationErrorResponseFactory.CreateInvalidBody(new EchoMessageResolver(), statusCode);

        Assert.Equal(code, response.Code);
        Assert.Equal(error, response.Error);
        Assert.Equal(description, response.ErrorDescription);
        Assert.Empty(response.Errors);
    }

    [Fact]
    public async Task Create_WhenMessageFilesDefineTheKeys_LocalizesEveryDescriptionInTheRequestedLanguage()
    {
        using PipelineMessageDirectory messages = new();

        messages.Write("en", "validation.json", """{"required":"Required.","min":{"string":"At least {0} characters."}}""");
        messages.Write("nl", "validation.json", """{"required":"Verplicht.","min":{"string":"Minstens {0} tekens."}}""");
        messages.Write("nl", "http-error.json", """{"422":"Ongeldige aanvraag."}""");

        await using TestApi api = await TestApi.StartAsync(new TestApiOptions
        {
            ContentRoot = messages.Root,
            UseMessageLocalization = true,
            MapEndpoints = endpoints => endpoints
                .MapPost("/minimal/signup", (PipelineSignupRequest request) => Results.Ok("ok"))
                .UseAspNetValidation()
        });

        using HttpRequestMessage request = new(HttpMethod.Post, "/minimal/signup");

        request.Content = new StringContent("""{"display_name":"ab"}""", new MediaTypeHeaderValue("application/json"));
        request.Headers.AcceptLanguage.ParseAdd("nl");

        using HttpResponseMessage response = await api.SendAsync(request);

        ValidationErrorResponse body = await ValidationBody.Read(response);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal("Ongeldige aanvraag.", body.ErrorDescription);
        Assert.Equal("Verplicht.", body.Errors["email"].ErrorDescription);
        Assert.Equal("Minstens 3 tekens.", body.Errors["display_name"].ErrorDescription);
        Assert.Equal("validation_required", body.Errors["email"].Error);
    }

    [Fact]
    public async Task Create_WhenNoMessageFileDefinesAKey_ReturnsTheKeyItself()
    {
        using PipelineMessageDirectory messages = new();

        messages.Write("en", "validation.json", """{"email":"Not an email."}""");

        await using TestApi api = await TestApi.StartAsync(new TestApiOptions
        {
            ContentRoot = messages.Root,
            UseMessageLocalization = true,
            MapEndpoints = endpoints => endpoints
                .MapPost("/minimal/signup", (PipelineSignupRequest request) => Results.Ok("ok"))
                .UseAspNetValidation()
        });

        using HttpResponseMessage response = await api.PostAsync("/minimal/signup", "{}");

        ValidationErrorResponse body = await ValidationBody.Read(response);

        Assert.Equal("http-error.422", body.ErrorDescription);
        Assert.Equal("validation.required", body.Errors["email"].ErrorDescription);
    }
}
