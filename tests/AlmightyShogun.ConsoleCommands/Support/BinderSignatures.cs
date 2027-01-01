using System.Reflection;

namespace AlmightyShogun.ConsoleCommands.Tests;

public static class BinderSignatures
{
    public static void Empty() { }

    public static void One<T>(T value) { }

    public static void Pair(int number, string text) { }

    public static void Tail(string first, params int[] rest) { }

    public static void NullableTail(params int?[] values) { }

    public static void NullableOptional(int? number = null) { }

    public static void EnumerableTail(params IEnumerable<string> names) { }

    public static void Optional(int number, int fallback = 5, string? label = null) { }

    public static void OptionalThenTail(int number, int fallback = 2, params string[] rest) { }

    public static void Unbindable(Stream stream, Span<int> span, IEnumerable<string> names, Action action) { }

    public static ParameterInfo[] Of(string methodName) => typeof(BinderSignatures).GetMethod(methodName)!.GetParameters();

    public static ParameterInfo[] OneOf(Type type) => typeof(BinderSignatures).GetMethod(nameof(One))!.MakeGenericMethod(type).GetParameters();
}
