using System.Net;

namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class RequestValidationFilterTests
{
    [Fact]
    public async Task OnActionExecutionAsync_WhenTheRequestIsValid_RunsTheAction()
    {
        await using TestApi api = await StartAsync();

        using HttpResponseMessage response = await api.PostAsync("/mvc/signup", """{"email":"a@b.c","display_name":"abc"}""");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task OnActionExecutionAsync_WhenRulesFail_Returns422WithEveryFieldKeyedAsTheClientSeesIt()
    {
        await using TestApi api = await StartAsync();

        using HttpResponseMessage response = await api.PostAsync("/mvc/signup", """{"display_name":"ab"}""");

        ValidationErrorResponse body = await ValidationBody.Read(response);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal("application/json; charset=utf-8", response.Content.Headers.ContentType?.ToString());
        Assert.Equal(422, body.Code);
        Assert.Equal("validation_error", body.Error);
        Assert.Equal("http-error.422", body.ErrorDescription);
        Assert.Equal(["display_name", "email"], body.Errors.Keys.Order());
        Assert.Equal("validation_required", body.Errors["email"].Error);
        Assert.Equal("validation.required", body.Errors["email"].ErrorDescription);
        Assert.Equal(ValidationError.From("validation.required", []).Code, body.Errors["email"].Code);
        Assert.Equal("validation.min.string(3)", body.Errors["display_name"].ErrorDescription);
    }

    [Fact]
    public async Task OnActionExecutionAsync_WhenAFluentValidatorFails_Returns422()
    {
        await using TestApi api = await StartAsync();

        using HttpResponseMessage response = await api.PostAsync("/mvc/fluent", """{"name":"toolong"}""");

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal("validation.max.string(5)", (await ValidationBody.Read(response)).Errors["name"].ErrorDescription);
    }

    [Fact]
    public async Task OnActionExecutionAsync_WhenAFormModelFails_Returns422()
    {
        await using TestApi api = await StartAsync();

        using HttpResponseMessage response = await api.PostAsync("/mvc/form", "name=", "application/x-www-form-urlencoded");

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal("validation.required", (await ValidationBody.Read(response)).Errors["name"].ErrorDescription);
    }

    [Fact]
    public async Task OnActionExecutionAsync_WhenAQueryModelFails_Returns422()
    {
        await using TestApi api = await StartAsync();

        using HttpResponseMessage response = await api.GetAsync("/mvc/query-request?name=toolong");

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal("validation.max.string(5)", (await ValidationBody.Read(response)).Errors["name"].ErrorDescription);
    }

    [Fact]
    public async Task OnActionExecutionAsync_WhenANonNullablePropertyHasNoRequiredAttribute_DoesNotRequireIt()
    {
        await using TestApi api = await StartAsync();

        using HttpResponseMessage response = await api.PostAsync("/mvc/non-nullable", "{}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task OnActionExecutionAsync_WhenTheMessageResolverIsScoped_ResolvesItPerRequest()
    {
        await using TestApi api = await StartAsync(true);

        using HttpResponseMessage response = await api.PostAsync("/mvc/signup", "{}");

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal("validation.required", (await ValidationBody.Read(response)).Errors["email"].ErrorDescription);
    }

    private static Task<TestApi> StartAsync(bool scopedMessageResolver = false) => TestApi.StartAsync(new TestApiOptions
    {
        Controllers = true,
        ScopedMessageResolver = scopedMessageResolver,
        Validators = [typeof(PipelineFluentRequestValidator)]
    });
}
