using System.Net;

namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class ValidationErrorResultTests
{
    [Fact]
    public async Task Create_WhenReturnedFromAnAction_Answers422WithTheOneFieldError()
    {
        await using TestApi api = await TestApi.StartAsync(new TestApiOptions { Controllers = true });

        using HttpResponseMessage response = await api.PostAsync("/mvc/unique", """{"name":"ok"}""");

        ValidationErrorResponse body = await ValidationBody.Read(response);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal(422, body.Code);
        Assert.Equal("validation_error", body.Error);
        Assert.Equal("http-error.422", body.ErrorDescription);
        Assert.Equal("email", Assert.Single(body.Errors).Key);
        Assert.Equal("validation_unique", body.Errors["email"].Error);
        Assert.Equal("validation.unique(taken)", body.Errors["email"].ErrorDescription);
    }
}
