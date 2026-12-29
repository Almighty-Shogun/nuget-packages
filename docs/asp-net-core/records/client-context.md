---
fields:
    - name: IpAddress
      description: The client IP address from the connection, or `null` when it is not available.
      type: string?

    - name: UserAgent
      description: The raw User-Agent header value, or `null` when the header is absent, empty, or whitespace.
      type: string?
---

# ClientContext

What one request says about the client behind it, read through [`GetClientContext`](../extensions/get-client-context). Both values are a snapshot rather than a live read, so the record can be handed to a background job or an audit record after the request has ended. `UserAgent` is the header exactly as sent, unparsed; call [`GetUserAgent`](../extensions/get-user-agent) when the browser or device is what matters.

::: warning
Neither value identifies a caller, so use them for logging and auditing, never for an authorization decision. `IpAddress` comes from `HttpContext.Connection.RemoteIpAddress`, never from a request header; behind a proxy, configure [`AddCloudflareHeaders`](../extensions/add-cloudflare-headers) and `app.UseForwardedHeaders()` so the connection address is the real client.
:::

<FrontmatterDocs/>

## Type signature

```csharp
public sealed record ClientContext
{
    public required string? IpAddress { get; init; }
    public required string? UserAgent { get; init; }
}
```
