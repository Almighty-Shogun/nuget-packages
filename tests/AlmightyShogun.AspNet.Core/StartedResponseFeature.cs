using Microsoft.AspNetCore.Http.Features;

namespace AlmightyShogun.AspNet.Core.Tests;

public sealed class StartedResponseFeature : HttpResponseFeature
{
    public override bool HasStarted => true;
}
