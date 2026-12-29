using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;

namespace AlmightyShogun.AspNet.RequestValidation.Tests;

// TestServer enforces no body size limit; this stands in for Kestrel's: it reports the limit as a feature and throws
// Kestrel's BadHttpRequestException(413) on the first read of a body whose declared length is over it.
public sealed class PipelineBodySizeLimit : IHttpMaxRequestBodySizeFeature
{
    public bool IsReadOnly => false;

    public long? MaxRequestBodySize { get; set; }

    public static void Apply(HttpContext context, long limit)
    {
        context.Features.Set<IHttpMaxRequestBodySizeFeature>(new PipelineBodySizeLimit { MaxRequestBodySize = limit });

        if (context.Request.ContentLength > limit)
        {
            context.Request.Body = new PipelineOversizedBodyStream();
        }
    }
}
