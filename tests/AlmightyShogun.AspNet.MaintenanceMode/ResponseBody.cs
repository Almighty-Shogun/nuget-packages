using System.Text.Json;

namespace AlmightyShogun.AspNet.MaintenanceMode.Tests;

public static class ResponseBody
{
    private static readonly JsonSerializerOptions _webOptions = new(JsonSerializerDefaults.Web);

    public static async Task<T> ReadJson<T>(Stream body) => JsonSerializer.Deserialize<T>(await Read(body), _webOptions)!;

    public static async Task<string> Read(Stream body)
    {
        body.Position = 0;

        using StreamReader reader = new(body, leaveOpen: true);

        return await reader.ReadToEndAsync(TestContext.Current.CancellationToken);
    }
}
