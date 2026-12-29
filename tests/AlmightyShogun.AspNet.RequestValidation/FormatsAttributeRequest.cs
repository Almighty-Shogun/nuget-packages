namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class FormatsAttributeRequest
{
    [Ip]
    public string? Ip { get; init; }

    [Url]
    public string? Url { get; init; }

    [Ipv4]
    public string? Ipv4 { get; init; }

    [Ipv6]
    public string? Ipv6 { get; init; }

    [Json]
    public string? Json { get; init; }

    [Ulid]
    public string? Ulid { get; init; }

    [Uuid]
    public string? Uuid { get; init; }

    [Email]
    public string? Email { get; init; }

    [HexColor]
    public string? HexColor { get; init; }

    [Timezone]
    public string? Timezone { get; init; }

    [MacAddress]
    public string? MacAddress { get; init; }
}
