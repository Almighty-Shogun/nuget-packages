using System.Runtime.ExceptionServices;

namespace AlmightyShogun.Utils.Tests;

// Console.In and Console.Out belong to the process: each test swaps them and puts the originals back.
public sealed class ConsoleUtilsTests : IDisposable
{
    private readonly StringWriter _output = new();

    private const string _prompt = "[QUESTION] Name: ";

    private readonly TextReader _originalIn = Console.In;

    private readonly TextWriter _originalOut = Console.Out;

    public ConsoleUtilsTests()
    {
        Console.SetOut(_output);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("staging")]
    public async Task AskQuestionAsync_WhenAnAnswerIsTyped_ReturnsIt(string? defaultValue)
    {
        Console.SetIn(new StringReader("production\n"));

        string? answer = await ConsoleUtils.AskQuestionAsync("Name", defaultValue, TestContext.Current.CancellationToken);

        Assert.Equal("production", answer);
        Assert.Equal(1, Prompts());
    }

    [Theory]
    [InlineData("")]
    [InlineData("\n")]
    public async Task AskQuestionAsync_WhenTheAnswerIsEmptyOrTheInputEnded_ReturnsTheDefault(string input)
    {
        Console.SetIn(new StringReader(input));

        string? answer = await ConsoleUtils.AskQuestionAsync("Name", "staging", TestContext.Current.CancellationToken);

        Assert.Equal("staging", answer);
        Assert.Equal(1, Prompts());
    }

    [Fact]
    public async Task AskQuestionAsync_WhenTheAnswerIsEmptyWithoutADefault_AsksAgain()
    {
        Console.SetIn(new StringReader("\n\nproduction\n"));

        string? answer = await ConsoleUtils.AskQuestionAsync("Name", cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal("production", answer);
        Assert.Equal(3, Prompts());
    }

    [Fact]
    public async Task AskQuestionAsync_WhenTheInputEndsWithoutADefault_ReturnsNull()
    {
        Console.SetIn(new StringReader("\n"));

        string? answer = await ConsoleUtils.AskQuestionAsync("Name", cancellationToken: TestContext.Current.CancellationToken);

        Assert.Null(answer);
        Assert.Equal(2, Prompts());
    }

    [Fact]
    public async Task AskQuestionAsync_WhenCanceled_ThrowsOperationCanceledException()
    {
        Console.SetIn(new StringReader("production\n"));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            async () => await ConsoleUtils.AskQuestionAsync("Name", "staging", new CancellationToken(true))
        );
    }

    [Fact]
    public void RemoveLastLine_WhenTheOutputIsRedirected_ReturnsWithoutTouchingTheCursor()
    {
        Assert.SkipUnless(Console.IsOutputRedirected, "The output of this test run goes to a terminal.");

        // On Windows, reading the cursor of a redirected handle throws an IOException that RemoveLastLine swallows,
        // so an exception thrown on this thread shows that it touched the cursor.
        int thread = Environment.CurrentManagedThreadId;
        var thrown = new List<Exception>();

        EventHandler<FirstChanceExceptionEventArgs> collect = (_, eventArgs) =>
        {
            if (Environment.CurrentManagedThreadId == thread)
            {
                thrown.Add(eventArgs.Exception);
            }
        };

        AppDomain.CurrentDomain.FirstChanceException += collect;

        try
        {
            ConsoleUtils.RemoveLastLine();
        }
        finally
        {
            AppDomain.CurrentDomain.FirstChanceException -= collect;
        }

        Assert.Empty(thrown);
        Assert.Equal("", _output.ToString());
    }

    [Fact]
    public void PreventCancellation_WhenCalledRepeatedly_DoesNotThrow()
    {
        // That the handler is attached once and suppresses Ctrl+C is not observable here: the runtime keeps its handler
        // list private and ConsoleCancelEventArgs cannot be constructed. Only repeated calls not throwing is checked.
        Exception? exception = Record.Exception(() => Parallel.For(0, 16, _ => ConsoleUtils.PreventCancellation()));

        Assert.Null(exception);
    }

    public void Dispose()
    {
        Console.SetIn(_originalIn);
        Console.SetOut(_originalOut);
        _output.Dispose();
    }

    // The number of times the question was asked.
    private int Prompts() => _output.ToString().Split(_prompt).Length - 1;
}
