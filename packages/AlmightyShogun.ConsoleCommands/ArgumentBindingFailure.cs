namespace AlmightyShogun.ConsoleCommands;

/// <summary>
/// Represents a console argument that could not be converted to its handler parameter.
/// </summary>
///
/// <param name="ParameterName">The name of the parameter that could not be bound.</param>
/// <param name="ExpectedType">The type the argument had to convert to, without <see cref="Nullable{T}"/>.</param>
///
/// <author>Almighty-Shogun</author>
/// <since>Unreleased</since>
internal sealed record ArgumentBindingFailure(string? ParameterName, Type ExpectedType);
