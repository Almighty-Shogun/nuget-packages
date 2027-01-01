using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;

namespace AlmightyShogun.AspNet.MaintenanceMode.Tests;

// Behaves as a server response that has started: the status code and the headers can no longer change.
public sealed class StartedResponseFeature : IHttpResponseFeature
{
    public int StatusCode
    {
        get => StatusCodes.Status200OK;
        set => throw new InvalidOperationException("StatusCode cannot be set because the response has already started.");
    }

    public bool HasStarted => true;

    public string? ReasonPhrase { get; set; }

    public Stream Body { get; set; } = Stream.Null;

    public IHeaderDictionary Headers { get; set; } = new HeaderDictionary { IsReadOnly = true };

    public void OnStarting(Func<object, Task> callback, object state)
    {
    }

    public void OnCompleted(Func<object, Task> callback, object state)
    {
    }
}
