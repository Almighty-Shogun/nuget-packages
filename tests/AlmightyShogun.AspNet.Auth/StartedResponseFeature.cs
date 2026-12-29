using Microsoft.AspNetCore.Http.Features;

namespace AlmightyShogun.AspNet.Auth.Tests;

public sealed class StartedResponseFeature : HttpResponseFeature
{
    public override bool HasStarted => true;
}
