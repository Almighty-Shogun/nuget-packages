using System.Text.Json;
using AlmightyShogun.AspNet.Core;

namespace AlmightyShogun.AspNet.Auth.Credentials.Tests;

public static class ErrorBody
{
    private static readonly JsonSerializerOptions _webOptions = new(JsonSerializerDefaults.Web);

    public static HttpErrorResponse Parse(string json) => JsonSerializer.Deserialize<HttpErrorResponse>(json, _webOptions)!;

    public static async Task<HttpErrorResponse> Read(HttpResponseMessage response)
        => Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));

    public static async Task<HttpErrorResponse> Read(Stream body)
    {
        body.Position = 0;

        using StreamReader reader = new(body);

        return Parse(await reader.ReadToEndAsync(TestContext.Current.CancellationToken));
    }
}
