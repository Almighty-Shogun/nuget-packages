namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Compares <see cref="DateTime"/> values by their UTC instant, treating an unspecified kind as UTC.
/// </summary>
///
/// <author>Almighty-Shogun</author>
/// <since>Unreleased</since>
internal sealed class ValidationDateEqualityComparer : IEqualityComparer<DateTime>, IEqualityComparer<DateTime?>
{
    /// <summary>
    /// The shared comparer instance.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    public static readonly ValidationDateEqualityComparer Instance = new();

    /// <summary>
    /// Returns a comparer for <typeparamref name="T"/>.
    /// </summary>
    ///
    /// <typeparam name="T">The compared type.</typeparam>
    ///
    /// <returns>
    /// This comparer for <see cref="DateTime"/> and nullable <see cref="DateTime"/>; otherwise, the default equality comparer.
    /// </returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    public static IEqualityComparer<T> For<T>() => Instance as IEqualityComparer<T> ?? EqualityComparer<T>.Default;

    /// <inheritdoc />
    public bool Equals(DateTime x, DateTime y) => ToUtcTicks(x) == ToUtcTicks(y);

    /// <inheritdoc />
    public int GetHashCode(DateTime obj) => ToUtcTicks(obj).GetHashCode();

    /// <inheritdoc />
    public bool Equals(DateTime? x, DateTime? y) => x.HasValue && y.HasValue ? Equals(x.Value, y.Value) : x.HasValue == y.HasValue;

    /// <inheritdoc />
    public int GetHashCode(DateTime? obj) => obj.HasValue ? GetHashCode(obj.Value) : 0;

    /// <summary>
    /// Converts a date to its UTC ticks.
    /// </summary>
    ///
    /// <param name="dateTime">The date to convert.</param>
    ///
    /// <returns>The UTC ticks.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static long ToUtcTicks(DateTime dateTime) => ValidationDate.ToDateTimeOffset(dateTime).UtcTicks;
}
