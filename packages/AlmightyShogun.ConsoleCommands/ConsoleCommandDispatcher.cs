using System.Text;
using System.Reflection;
using Microsoft.Extensions.Logging;
using System.Runtime.ExceptionServices;
using Microsoft.Extensions.DependencyInjection;

namespace AlmightyShogun.ConsoleCommands;

/// <summary>
/// Resolves and executes registered console commands from input lines.
/// </summary>
///
/// <author>Almighty-Shogun</author>
/// <since>Unreleased</since>
internal sealed class ConsoleCommandDispatcher
{
    /// <summary>
    /// The maximum number of characters of an unknown command name written to the log.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private const int _maxLoggedNameLength = 64;

    /// <summary>
    /// Creates the scope used for each command invocation.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private readonly IServiceScopeFactory _scopeFactory;

    /// <summary>
    /// The logger used for command lookup, execution, and argument errors.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>1.0.0</since>
    private readonly ILogger<ConsoleCommandHandler> _logger;

    /// <summary>
    /// Maps command names and aliases to their descriptors.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>1.0.0</since>
    private readonly Dictionary<string, ConsoleCommandDescriptor> _commands = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Creates a command dispatcher from the registered command descriptors.
    /// </summary>
    ///
    /// <param name="logger">The logger used during command dispatch.</param>
    /// <param name="scopeFactory">The factory used to create command invocation scopes.</param>
    /// <param name="descriptors">The registered console command descriptors.</param>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    public ConsoleCommandDispatcher(
        ILogger<ConsoleCommandHandler> logger,
        IServiceScopeFactory scopeFactory,
        IEnumerable<ConsoleCommandDescriptor> descriptors
    )
    {
        // The logger keeps the handler's category, which consumers filter the console command logs on.
        _logger = logger;
        _scopeFactory = scopeFactory;

        foreach (ConsoleCommandDescriptor descriptor in descriptors)
        {
            Register(descriptor.Name, descriptor);

            foreach (string alias in descriptor.Aliases)
            {
                Register(alias, descriptor);
            }
        }
    }

    /// <summary>
    /// Dispatches an input line to the matching console command.
    /// </summary>
    ///
    /// <param name="input">The non-empty input line to dispatch.</param>
    /// <param name="cancellationToken">The cancellation token forwarded to the command.</param>
    ///
    /// <returns>
    /// The command failure, or <c>null</c> when the command ran, its sub-commands were listed, or the line was rejected with a warning.
    /// </returns>
    ///
    /// <exception cref="OperationCanceledException">
    /// The operation was canceled.
    /// </exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>1.0.0</since>
    public async Task<ConsoleCommandErrorEvent?> DispatchAsync(string input, CancellationToken cancellationToken)
    {
        string line = input.TrimStart();

        int separatorIndex = line.AsSpan().IndexOfAnyWhiteSpace();
        string commandName = separatorIndex < 0 ? line : line[..separatorIndex];

        string argumentText = separatorIndex < 0 ? string.Empty : line[(separatorIndex + 1)..];

        if (!_commands.TryGetValue(commandName, out ConsoleCommandDescriptor? descriptor))
        {
            LogUnknownCommand(commandName);

            return null;
        }

        string subCommandText = argumentText.TrimStart();

        int subCommandSeparatorIndex = subCommandText.AsSpan().IndexOfAnyWhiteSpace();
        string subCommandName = subCommandSeparatorIndex < 0 ? subCommandText : subCommandText[..subCommandSeparatorIndex];

        if (FindSubCommand(descriptor, subCommandName) is { } subCommand)
        {
            string subCommandArgumentText = subCommandSeparatorIndex < 0 ? string.Empty : subCommandText[(subCommandSeparatorIndex + 1)..];

            return await RunAsync(
                commandName,
                descriptor,
                $"{descriptor.Name} {subCommand.Name}",
                subCommand.HandlerMethod,
                subCommand.IgnoreExtraArgs,
                subCommandArgumentText,
                cancellationToken
            );
        }

        if (descriptor.HandlerMethod is { } handlerMethod)
        {
            return await RunAsync(
                commandName,
                descriptor,
                descriptor.Name,
                handlerMethod,
                descriptor.IgnoreExtraArgs,
                argumentText,
                cancellationToken
            );
        }

        if (subCommandName.Length is 0)
        {
            LogSubCommands(descriptor);
        }
        else
        {
            LogUnknownSubCommand(descriptor, subCommandName);
        }

        return null;
    }

    /// <summary>
    /// Parses, binds and invokes one command or sub-command handler in its own scope.
    /// </summary>
    ///
    /// <param name="commandName">The command name or alias as typed.</param>
    /// <param name="descriptor">The command descriptor.</param>
    /// <param name="displayName">The name logged for argument errors, with the sub-command name for a sub-command.</param>
    /// <param name="handlerMethod">The <c>ExecuteAsync</c> or sub-command method.</param>
    /// <param name="ignoreExtraArgs">Whether arguments beyond the handler parameters are ignored.</param>
    /// <param name="argumentText">The text after the command or sub-command name.</param>
    /// <param name="cancellationToken">The cancellation token forwarded to the handler.</param>
    ///
    /// <returns>The command failure, or <c>null</c> when the handler ran or the line was rejected with a warning.</returns>
    ///
    /// <exception cref="OperationCanceledException">
    /// The operation was canceled.
    /// </exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private async Task<ConsoleCommandErrorEvent?> RunAsync(
        string commandName,
        ConsoleCommandDescriptor descriptor,
        string displayName,
        MethodInfo handlerMethod,
        bool ignoreExtraArgs,
        string argumentText,
        CancellationToken cancellationToken
    )
    {
        if (!TryParseArguments(displayName, descriptor.ArgumentParsing, argumentText, out string[] arguments))
            return null;

        ParameterInfo[] parameters = handlerMethod.GetParameters();
        ParameterInfo[] argumentParameters = CommandMetadata.GetArgumentParameters(parameters);

        if (!TryBindArguments(displayName, ignoreExtraArgs, argumentParameters, arguments, out object?[] values))
            return null;

        object?[] invocationValues = argumentParameters.Length < parameters.Length ? [.. values, cancellationToken] : values;

        try
        {
            await using AsyncServiceScope scope = _scopeFactory.CreateAsyncScope();

            object command = scope.ServiceProvider.GetRequiredService(descriptor.ImplementationType);

            await InvokeAsync(handlerMethod, command, invocationValues);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Shutdown owns cancellation, whichever token the command awaited: the loop stops quietly.
            throw;
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "The {CommandName:y} console command failed", commandName);

            return new ConsoleCommandErrorEvent(commandName, exception);
        }

        return null;
    }

    /// <summary>
    /// Registers a command name or alias in the dispatch table.
    /// </summary>
    ///
    /// <param name="name">The command name or alias.</param>
    /// <param name="descriptor">The command descriptor.</param>
    ///
    /// <remarks>
    /// A name already taken by another command type keeps its first command and logs a warning.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private void Register(string name, ConsoleCommandDescriptor descriptor)
    {
        if (_commands.TryAdd(name, descriptor)) return;

        ConsoleCommandDescriptor existing = _commands[name];

        // Registration rejects a name claimed twice, but descriptors copied from another service collection bypass it.
        if (existing.ImplementationType != descriptor.ImplementationType && _logger.IsEnabled(LogLevel.Warning))
        {
            _logger.LogWarning(
                "{Name:y} is already registered by {Existing:c}, so {Skipped:c} will never be invocable under that name",
                name,
                existing.ImplementationType.Name,
                descriptor.ImplementationType.Name
            );
        }
    }

    /// <summary>
    /// Logs an unknown command name, with the closest registered name when one is close enough.
    /// </summary>
    ///
    /// <param name="commandName">The unknown command name; only its first characters are logged.</param>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private void LogUnknownCommand(string commandName)
    {
        if (!_logger.IsEnabled(LogLevel.Warning)) return;

        string? suggestion = FindClosest(commandName, _commands.Keys);

        string loggedName = CutForLog(commandName);

        if (suggestion is null)
        {
            _logger.LogWarning("{CommandName:y} is not registered as a console command", loggedName);
        }
        else
        {
            _logger.LogWarning(
                "{CommandName:y} is not registered as a console command. Did you mean {Suggestion:c}?",
                loggedName,
                suggestion
            );
        }
    }

    /// <summary>
    /// Logs the sub-commands of a command, each with its description.
    /// </summary>
    ///
    /// <param name="descriptor">The command descriptor.</param>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private void LogSubCommands(ConsoleCommandDescriptor descriptor)
    {
        if (!_logger.IsEnabled(LogLevel.Information)) return;

        _logger.LogInformation("Sub-commands of {CommandName:c}:", descriptor.Name);

        foreach (ConsoleSubCommandDescriptor subCommand in descriptor.SubCommands)
        {
            if (string.IsNullOrWhiteSpace(subCommand.Description))
            {
                _logger.LogInformation("{SubCommandName:c}", subCommand.Name);
            }
            else
            {
                _logger.LogInformation("{SubCommandName:c}: {Description}", subCommand.Name, subCommand.Description);
            }
        }
    }

    /// <summary>
    /// Logs an unknown sub-command name, with the closest sub-command name or alias when one is close enough.
    /// </summary>
    ///
    /// <param name="descriptor">The command descriptor.</param>
    /// <param name="subCommandName">The unknown sub-command name; only its first characters are logged.</param>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private void LogUnknownSubCommand(ConsoleCommandDescriptor descriptor, string subCommandName)
    {
        if (!_logger.IsEnabled(LogLevel.Warning)) return;

        IEnumerable<string> candidates = descriptor.SubCommands.SelectMany(subCommand => subCommand.Aliases.Prepend(subCommand.Name));

        string? suggestion = FindClosest(subCommandName, candidates);

        string loggedName = CutForLog(subCommandName);

        if (suggestion is null)
        {
            _logger.LogWarning("{SubCommandName:y} is not a sub-command of {CommandName:c}", loggedName, descriptor.Name);
        }
        else
        {
            _logger.LogWarning(
                "{SubCommandName:y} is not a sub-command of {CommandName:c}. Did you mean {Suggestion:c}?",
                loggedName,
                descriptor.Name,
                suggestion
            );
        }
    }

    /// <summary>
    /// Attempts to split the argument text by the command's parsing mode, logging a warning when it is malformed.
    /// </summary>
    ///
    /// <param name="commandName">The name logged when parsing fails.</param>
    /// <param name="parsingMode">The parsing mode of the command.</param>
    /// <param name="argumentText">The text after the command or sub-command name.</param>
    /// <param name="arguments">The parsed arguments, or an empty array when parsing fails.</param>
    ///
    /// <returns><c>true</c> if the arguments were parsed; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private bool TryParseArguments(string commandName, ArgumentParsingMode parsingMode, string argumentText, out string[] arguments)
    {
        try
        {
            arguments = parsingMode switch
            {
                ArgumentParsingMode.Spaces => argumentText.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries),
                ArgumentParsingMode.Quotes => TokenizeQuoted(argumentText),
                _ => throw new InvalidOperationException($"Unknown argument parsing mode: {parsingMode}")
            };

            return true;
        }
        catch (FormatException exception)
        {
            if (_logger.IsEnabled(LogLevel.Warning))
            {
                _logger.LogWarning("Invalid arguments on command {Name:c}. {Reason}", commandName, exception.Message);
            }

            arguments = [];

            return false;
        }
    }

    /// <summary>
    /// Attempts to bind the arguments to the handler parameters, logging a warning when the count or a value is invalid.
    /// </summary>
    ///
    /// <param name="commandName">The name logged when the argument count is invalid.</param>
    /// <param name="ignoreExtraArgs">Whether arguments beyond the handler parameters are ignored.</param>
    /// <param name="parameters">The handler parameters, excluding a trailing cancellation token.</param>
    /// <param name="arguments">The parsed arguments.</param>
    /// <param name="values">The bound values, or an empty array when binding fails.</param>
    ///
    /// <returns><c>true</c> if every argument was bound; otherwise, <c>false</c>.</returns>
    ///
    /// <remarks>
    /// A failed conversion logs the parameter name and expected type, never the argument value.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private bool TryBindArguments(
        string commandName,
        bool ignoreExtraArgs,
        ParameterInfo[] parameters,
        string[] arguments,
        out object?[] values
    )
    {
        if (!CommandArgumentBinder.IsArgumentCountValid(parameters, arguments.Length, ignoreExtraArgs))
        {
            values = [];

            LogInvalidArgumentCount(commandName, parameters, arguments.Length);

            return false;
        }

        if (CommandArgumentBinder.TryBind(parameters, arguments, out values, out ArgumentBindingFailure? failure))
            return true;

        if (!_logger.IsEnabled(LogLevel.Warning))
            return false;

        if (failure.ExpectedType.IsEnum)
        {
            _logger.LogWarning(
                "Invalid enum value for parameter {ParamName:b}. Valid values are: {ValidValues:c}",
                failure.ParameterName,
                string.Join(", ", Enum.GetNames(failure.ExpectedType))
            );
        }
        else
        {
            _logger.LogWarning(
                "Cannot convert the value for parameter {ParamName:b} to type {Type:c}",
                failure.ParameterName,
                failure.ExpectedType.Name
            );
        }

        return false;
    }

    /// <summary>
    /// Logs that a command received an invalid number of arguments.
    /// </summary>
    ///
    /// <param name="commandName">The primary command name, followed by the sub-command name for a sub-command.</param>
    /// <param name="parameters">The handler parameters, excluding a trailing cancellation token.</param>
    /// <param name="argumentCount">The number of parsed arguments.</param>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private void LogInvalidArgumentCount(string commandName, ParameterInfo[] parameters, int argumentCount)
    {
        if (!_logger.IsEnabled(LogLevel.Warning)) return;

        if (CommandArgumentBinder.HasVariadicTail(parameters))
        {
            _logger.LogWarning(
                "Invalid number of parameters on command {Name:c}. Expected at least {ParametersLength}, got {ArgsLength}",
                commandName,
                CommandArgumentBinder.GetMinimumArgumentCount(parameters),
                argumentCount
            );
        }
        else
        {
            _logger.LogWarning(
                "Invalid number of parameters on command {Name:c}. Expected {ParametersLength}, got {ArgsLength}",
                commandName,
                parameters.Length,
                argumentCount
            );
        }
    }

    /// <summary>
    /// Finds the candidate name closest to an unmatched name.
    /// </summary>
    ///
    /// <param name="name">The unmatched name.</param>
    /// <param name="candidates">The names to compare against.</param>
    ///
    /// <returns>The closest acceptable match, or <c>null</c> when none is close enough.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static string? FindClosest(string name, IEnumerable<string> candidates)
    {
        int threshold = Math.Max(1, name.Length / 3);

        string? closest = null;
        int closestDistance = threshold + 1;

        foreach (string candidate in candidates)
        {
            // The distance is at least the length difference, so such a candidate can never be close enough.
            if (Math.Abs(candidate.Length - name.Length) > threshold) continue;

            int distance = Distance(name, candidate);

            if (distance >= closestDistance) continue;

            closestDistance = distance;
            closest = candidate;
        }

        return closest;
    }

    /// <summary>
    /// Invokes a command handler and awaits its task, rethrowing the exception the handler threw.
    /// </summary>
    ///
    /// <param name="handlerMethod">The <c>ExecuteAsync</c> or sub-command method.</param>
    /// <param name="command">The resolved command instance.</param>
    /// <param name="values">The bound parameter values.</param>
    ///
    /// <returns>A task that completes when the handler finishes.</returns>
    ///
    /// <exception cref="InvalidOperationException">
    /// The handler returned <c>null</c> or a result that is not a task.
    /// </exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static async Task InvokeAsync(MethodInfo handlerMethod, object command, object?[] values)
    {
        try
        {
            await (handlerMethod.Invoke(command, values) switch
            {
                Task task => task,
                ValueTask valueTask => valueTask.AsTask(),
                null => throw new InvalidOperationException($"{handlerMethod.DeclaringType?.Name}.{handlerMethod.Name} returned null."),
                _ => throw new InvalidOperationException($"{handlerMethod.DeclaringType?.Name}.{handlerMethod.Name} returned an unsupported result.")
            });
        }
        catch (TargetInvocationException exception) when (exception.InnerException is not null)
        {
            ExceptionDispatchInfo.Capture(exception.InnerException).Throw();
        }
    }

    /// <summary>
    /// Splits quote-aware command arguments while preserving whitespace inside quoted values.
    /// </summary>
    ///
    /// <param name="input">The raw argument text.</param>
    ///
    /// <returns>The parsed argument tokens.</returns>
    ///
    /// <exception cref="FormatException">
    /// Thrown when a quoted argument is not terminated.
    /// </exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static string[] TokenizeQuoted(string input)
    {
        List<string> tokens = [];

        var inQuotes = false;
        var tokenStarted = false;
        var current = new StringBuilder();

        foreach (char character in input)
        {
            if (character is '"')
            {
                inQuotes = !inQuotes;
                tokenStarted = true;

                continue;
            }

            if (char.IsWhiteSpace(character) && !inQuotes)
            {
                if (!tokenStarted) continue;

                tokens.Add(current.ToString());
                current.Clear();

                tokenStarted = false;

                continue;
            }

            current.Append(character);

            tokenStarted = true;
        }

        if (inQuotes)
            throw new FormatException("Unterminated quoted argument.");

        if (tokenStarted)
        {
            tokens.Add(current.ToString());
        }

        return [.. tokens];
    }

    /// <summary>
    /// Cuts a typed name to the length written to the log.
    /// </summary>
    ///
    /// <param name="name">The typed name.</param>
    ///
    /// <returns>The name, cut and followed by <c>...</c> when it is too long.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static string CutForLog(string name)
        => name.Length <= _maxLoggedNameLength ? name : $"{name[.._maxLoggedNameLength]}...";

    /// <summary>
    /// Finds the sub-command whose name or alias matches the typed word.
    /// </summary>
    ///
    /// <param name="descriptor">The command descriptor.</param>
    /// <param name="subCommandName">The word after the command name, or an empty string when there is none.</param>
    ///
    /// <returns>The matching sub-command, or <c>null</c> when none matches.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static ConsoleSubCommandDescriptor? FindSubCommand(ConsoleCommandDescriptor descriptor, string subCommandName)
    {
        if (subCommandName.Length is 0)
            return null;

        return descriptor.SubCommands
            .FirstOrDefault(subCommand => string.Equals(subCommand.Name, subCommandName, StringComparison.OrdinalIgnoreCase)
                                          || subCommand.Aliases.Contains(subCommandName, StringComparer.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Calculates the case-insensitive Levenshtein distance between two strings.
    /// </summary>
    ///
    /// <param name="left">The first string.</param>
    /// <param name="right">The second string.</param>
    ///
    /// <returns>The Levenshtein distance.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static int Distance(string left, string right)
    {
        var previous = new int[right.Length + 1];
        var current = new int[right.Length + 1];

        for (var j = 0; j <= right.Length; j++)
        {
            previous[j] = j;
        }

        for (var i = 1; i <= left.Length; i++)
        {
            current[0] = i;

            for (var j = 1; j <= right.Length; j++)
            {
                int substitution = char.ToLowerInvariant(left[i - 1]) == char.ToLowerInvariant(right[j - 1]) ? 0 : 1;

                current[j] = Math.Min(Math.Min(previous[j] + 1, current[j - 1] + 1), previous[j - 1] + substitution);
            }

            (previous, current) = (current, previous);
        }

        return previous[right.Length];
    }
}
