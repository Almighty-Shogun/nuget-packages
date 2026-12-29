using System.Text.Json;
using AlmightyShogun.AspNet.Core;

namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public static class ValidationBody
{
    private static readonly JsonSerializerOptions _webOptions = new(JsonSerializerDefaults.Web);

    public static ValidationErrorResponse Parse(string json) => JsonSerializer.Deserialize<ValidationErrorResponse>(json, _webOptions)!;

    public static async Task<ValidationErrorResponse> Read(HttpResponseMessage response)
        => Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));

    public static async Task<HttpErrorResponse> ReadHttpError(HttpResponseMessage response)
    {
        string json = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        return JsonSerializer.Deserialize<HttpErrorResponse>(json, _webOptions)!;
    }
}
