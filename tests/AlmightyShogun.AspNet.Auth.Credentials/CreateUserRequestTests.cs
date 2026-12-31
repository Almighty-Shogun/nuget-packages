namespace AlmightyShogun.AspNet.Auth.Credentials.Tests;

public sealed class CreateUserRequestTests
{
    [Fact]
    public void ToString_WhenCalled_HidesThePassword()
    {
        CreateUserRequest request = new() { Username = "ada", Email = "ada@example.com", Password = "Secret-Password-1", Role = "Admin" };

        Assert.DoesNotContain("Secret-Password-1", request.ToString());
        Assert.Contains("Admin", request.ToString());
    }

    [Fact]
    public void Constructor_WhenNothingIsSet_DefaultsToTheUserRoleWithoutPermissions()
    {
        CreateUserRequest request = new();

        Assert.Equal("User", request.Role);
        Assert.Empty(request.Permissions);
    }

    [Fact]
    public async Task Validation_WhenTheUsernameIsMissingAndThePasswordShort_RejectsBoth()
        => Assert.Equal(
            ["password", "username"],
            await RequestValidationApi.RejectedFieldsAsync<CreateUserRequest>(new { email = "ada@example.com", password = "Ab1!" })
        );
}
