namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Provides equality comparison across request field values, including different numeric types.
/// </summary>
///
/// <author>Almighty-Shogun</author>
/// <since>Unreleased</since>
internal static class ValidationComparison
{
    /// <summary>
    /// Compares numeric values as decimals and falls back to object equality otherwise.
    /// </summary>
    ///
    /// <param name="left">The first value to compare.</param>
    /// <param name="right">The second value to compare.</param>
    ///
    /// <returns><c>true</c> if the values are equal; otherwise, <c>false</c>.</returns>
    ///
    /// <remarks>
    /// Numeric strings are not converted to numbers.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    public static bool AreEqual(object? left, object? right)
    {
        if (TryGetComparableNumber(left, out decimal leftNumber) && TryGetComparableNumber(right, out decimal rightNumber))
            return leftNumber == rightNumber;

        return Equals(left, right);
    }

    /// <summary>
    /// Attempts to convert a non-string value to a comparable decimal.
    /// </summary>
    ///
    /// <param name="value">The value to convert.</param>
    /// <param name="number">The converted number when successful.</param>
    ///
    /// <returns><c>true</c> if the conversion succeeds; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool TryGetComparableNumber(object? value, out decimal number)
    {
        if (value is not string)
            return ValidationValue.TryGetNumber(value, out number);

        number = 0m;

        return false;
    }
}
