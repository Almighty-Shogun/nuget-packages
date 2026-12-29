using System.Text.Json;

namespace AlmightyShogun.AspNet.Core.Tests;

public static class ErrorBody
{
    private static readonly JsonSerializerOptions _webOptions = new(JsonSerializerDefaults.Web);

    public static HttpErrorResponse Parse(string json) => JsonSerializer.Deserialize<HttpErrorResponse>(json, _webOptions)!;

    public static async Task<string> Read(Stream body)
    {
        body.Position = 0;

        using StreamReader reader = new(body);

        return await reader.ReadToEndAsync(TestContext.Current.CancellationToken);
    }
}
