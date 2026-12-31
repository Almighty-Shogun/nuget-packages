using Microsoft.AspNetCore.Http.Features;

namespace AlmightyShogun.AspNet.Auth.Credentials.Tests;

public sealed class StartedResponseFeature : HttpResponseFeature
{
    public override bool HasStarted => true;
}
