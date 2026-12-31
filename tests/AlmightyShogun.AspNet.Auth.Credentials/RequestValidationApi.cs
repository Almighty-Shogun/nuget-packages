using System.Net;
using System.Text.Json;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using AlmightyShogun.AspNet.RequestValidation;

namespace AlmightyShogun.AspNet.Auth.Credentials.Tests;

// Posts a request model to an endpoint validated by ASP.NET Request Validation, as the documentation wires it.
public static class RequestValidationApi
{
    private static readonly JsonSerializerOptions _webOptions = new(JsonSerializerDefaults.Web);

    // The fields the validation rejected, sorted; empty when the request passed.
    public static async Task<string[]> RejectedFieldsAsync<TRequest>(object body) where TRequest : class
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync(
            configureServices: services => services.AddAspNetValidation(),
            mapEndpoints: endpoints => endpoints.MapPost("/validate", (TRequest _) => Results.NoContent()).UseAspNetValidation()
        );

        HttpResponseMessage response = await host.CreateClient().PostAsJsonAsync("/validate", body, TestContext.Current.CancellationToken);

        if (response.StatusCode is HttpStatusCode.NoContent)
            return [];

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);

        string json = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        return [.. JsonSerializer.Deserialize<ValidationErrorResponse>(json, _webOptions)!.Errors.Keys.Order()];
    }
}
