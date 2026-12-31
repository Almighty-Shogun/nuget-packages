namespace AlmightyShogun.AspNet.Auth.Credentials.Tests;

public sealed class TestUser : AuthUser
{
    public int? TenantId { get; set; }

    public TestTenant? Tenant { get; set; }
}
