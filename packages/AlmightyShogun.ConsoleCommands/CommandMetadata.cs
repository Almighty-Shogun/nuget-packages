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
            .. commandType
                .GetMethods(BindingFlags.Public | BindingFlags.Instance)
                .Where(method => string.Equals(method.Name, "ExecuteAsync", StringComparison.Ordinal))
        ];

        if (handlerMethods.Length is not 1)
        {
            error = $"{commandType.Name} must define exactly one public instance method named ExecuteAsync.";

            return false;
        }

        MethodInfo handlerMethod = handlerMethods[0];

        if (!IsAwaitableReturn(handlerMethod.ReturnType))
        {
            error = $"{commandType.Name}.ExecuteAsync must return {nameof(Task)} or {nameof(ValueTask)}. A command is only "
                    + "ever invoked by someone typing it at the prompt, so there is nowhere for a return value to go.";

            return false;
        }

        if (handlerMethod.IsGenericMethodDefinition)
        {
            error = $"{commandType.Name}.ExecuteAsync must not be generic.";

            return false;
        }

        ParameterInfo[] parameters = handlerMethod.GetParameters();

        if (parameters.Any(parameter => parameter.ParameterType.IsByRef))
        {
            error = $"{commandType.Name}.ExecuteAsync cannot declare ref, out, or in parameters.";

            return false;
        }

        for (var index = 0; index < parameters.Length; index++)
        {
            ParameterInfo parameter = parameters[index];

            if (parameter.ParameterType == typeof(CancellationToken))
            {
                if (index == parameters.Length - 1) continue;

                error = $"{commandType.Name}.ExecuteAsync may only declare CancellationToken as its final parameter.";

                return false;
            }

            if (parameter.ParameterType.IsArray && !parameter.IsDefined(typeof(ParamArrayAttribute), false))
            {
                error = $"{commandType.Name}.ExecuteAsync cannot declare array parameters unless they use params.";

                return false;
            }

            if (CommandArgumentBinder.CanBind(parameter)) continue;

            error = $"{commandType.Name}.ExecuteAsync cannot declare the parameter '{parameter.Name}' of type "
                    + $"{parameter.ParameterType.Name}, because a console argument cannot be converted to it.";

            return false;
        }

        descriptor = new ConsoleCommandDescriptor(
            attribute.Name,
            attribute.Description,
            aliasAttribute?.Aliases ?? [],
            commandType,
            handlerMethod,
            attribute.ArgumentParsing,
            attribute.IgnoreExtraArgs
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
