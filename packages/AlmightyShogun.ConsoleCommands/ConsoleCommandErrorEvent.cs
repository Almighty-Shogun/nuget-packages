namespace AlmightyShogun.ConsoleCommands;

/// <summary>
/// Provides information about a failed console command invocation.
/// </summary>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
public sealed class ConsoleCommandErrorEvent : EventArgs
{
    /// <summary>
    /// Gets the command name or alias that was invoked.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public string CommandName { get; }

    /// <summary>
    /// Gets the exception that caused the command to fail.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public Exception Exception { get; }

    /// <summary>
    /// Initializes a new instance of the <see cref="ConsoleCommandErrorEvent"/> class.
    /// </summary>
    ///
    /// <param name="commandName">The command name or alias that was invoked.</param>
    /// <param name="exception">The exception that caused the command to fail.</param>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    internal ConsoleCommandErrorEvent(string commandName, Exception exception)
    {
        CommandName = commandName;
        Exception = exception;
    }
}
