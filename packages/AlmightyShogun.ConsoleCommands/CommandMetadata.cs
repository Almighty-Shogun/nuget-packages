using System.Reflection;
using System.Diagnostics.CodeAnalysis;

namespace AlmightyShogun.ConsoleCommands;

/// <summary>
/// Validates and describes console command types.
/// </summary>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal static class CommandMetadata
{
    /// <summary>
    /// Attempts to validate the sub-command methods of a command type and describe them.
    /// </summary>
    ///
    /// <param name="commandType">The command type to validate.</param>
    /// <param name="parsingMode">The parsing mode of the command.</param>
    /// <param name="subCommands">The sub-commands sorted by name, or an empty array when validation fails.</param>
    /// <param name="error">The validation error when validation fails.</param>
    ///
    /// <returns><c>true</c> when every sub-command is valid; otherwise <c>false</c>.</returns>
    ///
    /// <remarks>
    /// A method with <see cref="AliasAttribute"/> or <see cref="ExampleAttribute"/> but no
    /// <see cref="ConsoleSubCommandAttribute"/> fails validation.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool TryDescribeSubCommands(
        Type commandType,
        ArgumentParsingMode parsingMode,
        out ConsoleSubCommandDescriptor[] subCommands,
        [NotNullWhen(false)] out string? error
    )
    {
        subCommands = [];
        error = null;

        List<ConsoleSubCommandDescriptor> described = [];
        Dictionary<string, MethodInfo> claimedNames = new(StringComparer.OrdinalIgnoreCase);

        foreach (List<MethodInfo> overrideChain in GetOverrideChains(commandType))
        {
            MethodInfo method = overrideChain[0];

            var label = $"{commandType.Name}.{method.Name}";

            var attribute = FindAttribute<ConsoleSubCommandAttribute>(overrideChain);
            var aliasAttribute = FindAttribute<AliasAttribute>(overrideChain);
            var exampleAttribute = FindAttribute<ExampleAttribute>(overrideChain);

            if (attribute is null)
            {
                if (aliasAttribute is null && exampleAttribute is null) continue;

                error = $"{label} declares {nameof(AliasAttribute)} or {nameof(ExampleAttribute)} without "
                        + $"{nameof(ConsoleSubCommandAttribute)}.";

                return false;
            }

            if (!TryValidateSubCommandMethod(label, method, out error))
                return false;

            if (!TryValidateHandler(label, method, out error))
                return false;

            IReadOnlyList<string> aliases = aliasAttribute?.Aliases ?? [];

            string[] names = [attribute.Name, .. aliases];

            foreach (string name in names)
            {
                if (claimedNames.TryAdd(name, method)) continue;

                MethodInfo owner = claimedNames[name];

                error = owner == method
                    ? $"{label} declares the sub-command name or alias '{name}' more than once."
                    : $"{label} declares the sub-command name or alias '{name}', which {commandType.Name}.{owner.Name} already declares.";

                return false;
            }

            if (!TryFormatExample(label, exampleAttribute, parsingMode, out string? example, out error))
                return false;

            described.Add(new ConsoleSubCommandDescriptor(
                attribute.Name,
                attribute.Description,
                aliases,
                method,
                attribute.IgnoreExtraArgs,
                example
            ));
        }

        subCommands = [.. described.OrderBy(subCommand => subCommand.Name, StringComparer.OrdinalIgnoreCase)];

        return true;
    }

    /// <summary>
    /// Groups the methods of a command type and its base types below <see cref="ConsoleCommandBase"/> by the method they override.
    /// </summary>
    ///
    /// <param name="commandType">The command type.</param>
    ///
    /// <returns>One chain per method, each starting with its most derived declaration.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static List<List<MethodInfo>> GetOverrideChains(Type commandType)
    {
        const BindingFlags declaredMethods = BindingFlags.Public
                                             | BindingFlags.NonPublic
                                             | BindingFlags.Instance
                                             | BindingFlags.Static
                                             | BindingFlags.DeclaredOnly;

        List<List<MethodInfo>> overrideChains = [];
        Dictionary<MethodInfo, List<MethodInfo>> chainsByDefinition = [];

        for (Type? type = commandType;
             type is not null && type != typeof(ConsoleCommandBase) && type != typeof(object);
             type = type.BaseType)
        {
            foreach (MethodInfo method in type.GetMethods(declaredMethods))
            {
                // The base types come after the type, so an override always starts its chain.
                MethodInfo definition = method.GetBaseDefinition();

                if (!chainsByDefinition.TryGetValue(definition, out List<MethodInfo>? overrideChain))
                {
                    overrideChain = [];
                    chainsByDefinition.Add(definition, overrideChain);
                    overrideChains.Add(overrideChain);
                }

                overrideChain.Add(method);
            }
        }

        return overrideChains;
    }

    /// <summary>
    /// Finds an attribute on the most derived method of an override chain that declares it.
    /// </summary>
    ///
    /// <typeparam name="TAttribute">The attribute type.</typeparam>
    /// <param name="overrideChain">The override chain, most derived method first.</param>
    ///
    /// <returns>The attribute, or <c>null</c> when no method in the chain declares it.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static TAttribute? FindAttribute<TAttribute>(List<MethodInfo> overrideChain) where TAttribute : Attribute
        => overrideChain
            .Select(method => method.GetCustomAttribute<TAttribute>())
            .FirstOrDefault(attribute => attribute is not null);

    /// <summary>
    /// Attempts to validate that a method can be a sub-command.
    /// </summary>
    ///
    /// <param name="label">The type and method name used in the error.</param>
    /// <param name="method">The sub-command method.</param>
    /// <param name="error">The validation error when validation fails.</param>
    ///
    /// <returns>
    /// <c>true</c> when the method is a public instance method, not named <c>ExecuteAsync</c>, returning a task; otherwise
    /// <c>false</c>.
    /// </returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool TryValidateSubCommandMethod(string label, MethodInfo method, [NotNullWhen(false)] out string? error)
    {
        error = method switch
        {
            { Name: "ExecuteAsync" } => $"{label} cannot be a sub-command, because ExecuteAsync is the command's own handler.",
            { IsPublic: false } => $"{label} must be public to be a sub-command.",
            { IsStatic: true } => $"{label} must be an instance method to be a sub-command.",
            _ when !IsAwaitableReturn(method.ReturnType) => $"{label} must return {nameof(Task)} or {nameof(ValueTask)} to be a sub-command.",
            _ => null
        };

        return error is null;
    }

    /// <summary>
    /// Attempts to validate the generic shape and parameters of a handler method.
    /// </summary>
    ///
    /// <param name="label">The type and method name used in the error.</param>
    /// <param name="method">The <c>ExecuteAsync</c> or sub-command method.</param>
    /// <param name="error">The validation error when validation fails.</param>
    ///
    /// <returns><c>true</c> when the method can be bound to console arguments; otherwise <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool TryValidateHandler(string label, MethodInfo method, [NotNullWhen(false)] out string? error)
    {
        error = null;

        if (method.IsGenericMethodDefinition)
        {
            error = $"{label} must not be generic.";

            return false;
        }

        ParameterInfo[] parameters = method.GetParameters();

        if (parameters.Any(parameter => parameter.ParameterType.IsByRef))
        {
            error = $"{label} cannot declare ref, out, or in parameters.";

            return false;
        }

        for (var index = 0; index < parameters.Length; index++)
        {
            ParameterInfo parameter = parameters[index];

            if (parameter.ParameterType == typeof(CancellationToken))
            {
                if (index == parameters.Length - 1) continue;

                error = $"{label} may only declare CancellationToken as its final parameter.";

                return false;
            }

            if (parameter.ParameterType.IsArray && !parameter.IsDefined(typeof(ParamArrayAttribute), false))
            {
                error = $"{label} cannot declare array parameters unless they use params.";

                return false;
            }

            if (CommandArgumentBinder.CanBind(parameter)) continue;

            error = $"{label} cannot declare the parameter '{parameter.Name}' of type {parameter.ParameterType.Name}, because a console "
                    + "argument cannot be converted to it.";

            return false;
        }

        return true;
    }

    /// <summary>
    /// Attempts to format example arguments according to the parsing mode.
    /// </summary>
    ///
    /// <param name="owner">The type, or type and method name, used in the error.</param>
    /// <param name="exampleAttribute">The declared example, or <c>null</c> when there is none.</param>
    /// <param name="parsingMode">The parsing mode of the command.</param>
    /// <param name="example">The formatted example, or <c>null</c> when none is declared or formatting fails.</param>
    /// <param name="error">The validation error when formatting fails.</param>
    ///
    /// <returns><c>true</c> when no example is declared or the parsing mode can represent it; otherwise <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool TryFormatExample(
        string owner,
        ExampleAttribute? exampleAttribute,
        ArgumentParsingMode parsingMode,
        out string? example,
        [NotNullWhen(false)] out string? error
    )
    {
        example = null;
        error = null;

        if (exampleAttribute is null)
            return true;

        string[] arguments = exampleAttribute.Arguments;

        if (parsingMode is ArgumentParsingMode.Spaces)
        {
            if (arguments.Any(static argument => argument.Length is 0 || argument.Any(char.IsWhiteSpace)))
            {
                error = $"{owner} declares an empty example argument or one containing whitespace, which "
                        + $"{nameof(ArgumentParsingMode.Spaces)} parsing cannot represent.";

                return false;
            }

            example = string.Join(" ", arguments);

            return true;
        }

        if (arguments.Any(static argument => argument.Contains('"')))
        {
            error = $"{owner} declares an example argument containing a quote, which {nameof(ArgumentParsingMode.Quotes)} parsing "
                    + "cannot represent.";

            return false;
        }

        example = string.Join(" ", arguments.Select(static argument => argument.Length is 0 || argument.Any(char.IsWhiteSpace)
            ? $"\"{argument}\""
            : argument)
        );

        return true;
    }

    /// <summary>
    /// Attempts to validate a command type and describe it.
    /// </summary>
    ///
    /// <param name="commandType">The command type to validate.</param>
    /// <param name="descriptor">The command descriptor when validation succeeds.</param>
    /// <param name="error">The validation error when validation fails.</param>
    ///
    /// <returns><c>true</c> when the command type is valid; otherwise <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    internal static bool TryDescribe(
        Type commandType,
        [NotNullWhen(true)] out ConsoleCommandDescriptor? descriptor,
        [NotNullWhen(false)] out string? error
    )
    {
        descriptor = null;
        error = null;

        var attribute = commandType.GetCustomAttribute<ConsoleCommandAttribute>();

        if (attribute is null)
        {
            error = $"{commandType.Name} must define {nameof(ConsoleCommandAttribute)} on the class.";

            return false;
        }

        if (!Enum.IsDefined(attribute.ArgumentParsing))
        {
            error = $"{commandType.Name} declares the unknown argument parsing mode '{attribute.ArgumentParsing}'.";

            return false;
        }

        var aliasAttribute = commandType.GetCustomAttribute<AliasAttribute>();

        if (aliasAttribute is not null)
        {
            HashSet<string> names = new(StringComparer.OrdinalIgnoreCase)
            {
                attribute.Name
            };

            foreach (string alias in aliasAttribute.Aliases)
            {
                if (names.Add(alias)) continue;

                error = $"{commandType.Name} declares the command name or alias '{alias}' more than once.";

                return false;
            }
        }

        MethodInfo[] handlerMethods =
        [
            .. GetOverrideChains(commandType)
                .Select(overrideChain => overrideChain[0])
                .Where(method => string.Equals(method.Name, "ExecuteAsync", StringComparison.Ordinal))
        ];

        if (handlerMethods.Any(method => !method.IsPublic || method.IsStatic))
        {
            error = $"{commandType.Name}.ExecuteAsync must be a public instance method.";

            return false;
        }

        if (handlerMethods.Length > 1)
        {
            error = $"{commandType.Name} must define exactly one public instance method named ExecuteAsync.";

            return false;
        }

        MethodInfo? handlerMethod = handlerMethods.Length is 1 ? handlerMethods[0] : null;

        if (handlerMethod is not null)
        {
            if (!IsAwaitableReturn(handlerMethod.ReturnType))
            {
                error = $"{commandType.Name}.ExecuteAsync must return {nameof(Task)} or {nameof(ValueTask)}. A command is only "
                        + "ever invoked by someone typing it at the prompt, so there is nowhere for a return value to go.";

                return false;
            }

            if (!TryValidateHandler($"{commandType.Name}.ExecuteAsync", handlerMethod, out error))
                return false;
        }

        if (!TryDescribeSubCommands(commandType, attribute.ArgumentParsing, out ConsoleSubCommandDescriptor[] subCommands, out error))
            return false;

        if (handlerMethod is null && subCommands.Length is 0)
        {
            error = $"{commandType.Name} must define a public instance method named ExecuteAsync or a method with "
                    + $"{nameof(ConsoleSubCommandAttribute)}.";

            return false;
        }

        var exampleAttribute = commandType.GetCustomAttribute<ExampleAttribute>();

        if (handlerMethod is null && exampleAttribute is not null)
        {
            error = $"{commandType.Name} declares {nameof(ExampleAttribute)} on the class without an ExecuteAsync method for it to "
                    + "match. Declare examples on the sub-command methods instead.";

            return false;
        }

        if (!TryFormatExample(commandType.Name, exampleAttribute, attribute.ArgumentParsing, out string? example, out error))
            return false;

        descriptor = new ConsoleCommandDescriptor(
            attribute.Name,
            attribute.Description,
            aliasAttribute?.Aliases ?? [],
            commandType,
            handlerMethod,
            attribute.ArgumentParsing,
            attribute.IgnoreExtraArgs,
            example,
            subCommands
        );

        return true;
    }

    /// <summary>
    /// Validates a command type and returns its metadata.
    /// </summary>
    ///
    /// <param name="commandType">The command type to validate.</param>
    ///
    /// <returns>The command descriptor.</returns>
    ///
    /// <exception cref="InvalidOperationException">
    /// Thrown when the command type is invalid.
    /// </exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    internal static ConsoleCommandDescriptor Describe(Type commandType)
        => TryDescribe(commandType, out ConsoleCommandDescriptor? descriptor, out string? error)
            ? descriptor
            : throw new InvalidOperationException(error);

    /// <summary>
    /// Gets the handler parameters that take console arguments.
    /// </summary>
    ///
    /// <param name="parameters">The handler parameters.</param>
    ///
    /// <returns>The parameters without a trailing <see cref="CancellationToken"/>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    internal static ParameterInfo[] GetArgumentParameters(ParameterInfo[] parameters)
        => parameters.Length > 0 && parameters[^1].ParameterType == typeof(CancellationToken) ? parameters[..^1] : parameters;

    /// <summary>
    /// Determines whether a command handler return type is supported.
    /// </summary>
    ///
    /// <param name="returnType">The handler return type.</param>
    ///
    /// <returns><c>true</c> for <see cref="Task"/> and <see cref="ValueTask"/>; otherwise <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    internal static bool IsAwaitableReturn(Type returnType) => returnType == typeof(Task) || returnType == typeof(ValueTask);
}
