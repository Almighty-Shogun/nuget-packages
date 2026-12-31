namespace AlmightyShogun.AspNet.Auth.Credentials.Tests;

// An entity of the consumer's own that every user query loads, so a tenant the scope tracks can meet a user the package read.
public sealed class TestTenant
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public List<TestUser> Users { get; set; } = [];
}
