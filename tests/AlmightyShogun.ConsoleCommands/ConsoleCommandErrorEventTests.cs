namespace AlmightyShogun.ConsoleCommands.Tests;

public sealed class ConsoleCommandErrorEventTests
{
    [Fact]
    public void Constructor_WhenCreated_CarriesTheCommandNameAndTheException()
    {
        InvalidOperationException exception = new("Boom");

        ConsoleCommandErrorEvent failure = new("boom", exception);

        Assert.Equal("boom", failure.CommandName);
        Assert.Same(exception, failure.Exception);
    }
}
