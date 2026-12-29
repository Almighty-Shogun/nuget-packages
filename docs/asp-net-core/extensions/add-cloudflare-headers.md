---
params:
    - name: clientIpHeader
      description: Header carrying the originating client address.
      type: string
      default: CF-Connecting-IP

    - name: additionalNetworks
      description: Extra trusted networks, for an application behind Cloudflare and an internal load balancer.
      type: 'IEnumerable<IPNetwork>?'
      default: 'null'

    - name: forwardLimit
      description: Number of proxy hops to walk. `null` walks every trusted hop.
      type: int?
      default: 'null'

returns: The same `IServiceCollection` instance with forwarded headers configured.
---

# AddCloudflareHeaders

Configures forwarded headers for an application behind Cloudflare, so `HttpContext.Connection.RemoteIpAddress` becomes the real client address read from `clientIpHeader` and `HttpRequest.Scheme` and `HttpRequest.IsHttps` reflect the original scheme from `X-Forwarded-Proto`. Without it, every request appears to come from a Cloudflare edge address, over whatever scheme the edge used to reach the application.

::: danger
This method only configures options. Nothing happens until `app.UseForwardedHeaders()` runs; without it the helper silently does nothing, and the proxy's address appears in every log.
:::

## Usage

::: code-group

```csharp [Program.cs]
using AlmightyShogun.AspNet.Core;

builder.Services.AddCloudflareHeaders();

WebApplication app = builder.Build();

app.UseForwardedHeaders();
app.UseHttpErrorResponses();
```

```csharp [BehindLoadBalancer.cs]
using System.Net;
using AlmightyShogun.AspNet.Core;

builder.Services.AddCloudflareHeaders(additionalNetworks: [IPNetwork.Parse("10.0.0.0/8")]);
```

:::

## Trusted networks

The forwarded headers are honored only from [Cloudflare's published ranges](../utilities/cloudflare-defaults) and `additionalNetworks`, and ignored from any other address. Existing `KnownIPNetworks` and `KnownProxies` entries, including ASP.NET Core's loopback defaults, are cleared, so the trusted set is exactly those networks.

<FrontmatterDocs/>

## Type signature

```csharp
public IServiceCollection AddCloudflareHeaders(
    string clientIpHeader = CloudflareDefaults.ClientIpHeader,
    IEnumerable<IPNetwork>? additionalNetworks = null,
    int? forwardLimit = null
);
```
