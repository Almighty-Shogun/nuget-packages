namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Provides fluent format and network address validation rules.
/// </summary>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
public sealed partial class RuleBuilder<TRequest, TProperty> where TRequest : class
{
    /// <summary>
    /// Requires a valid email address.
    /// </summary>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> Email()
    {
        _propertyRule.AddRule(new FormatValidationRule<TRequest, TProperty>(FormatMode.Email));

        return this;
    }

    /// <summary>
    /// Requires a hexadecimal color value.
    /// </summary>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> HexColor()
    {
        _propertyRule.AddRule(new FormatValidationRule<TRequest, TProperty>(FormatMode.HexColor));

        return this;
    }

    /// <summary>
    /// Requires a valid UUID.
    /// </summary>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> Uuid()
    {
        _propertyRule.AddRule(new FormatValidationRule<TRequest, TProperty>(FormatMode.Uuid));

        return this;
    }

    /// <summary>
    /// Requires a valid ULID.
    /// </summary>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> Ulid()
    {
        _propertyRule.AddRule(new FormatValidationRule<TRequest, TProperty>(FormatMode.Ulid));

        return this;
    }

    /// <summary>
    /// Requires a valid IPv4 or IPv6 address.
    /// </summary>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> Ip()
    {
        _propertyRule.AddRule(new IpValidationRule<TRequest, TProperty>(IpMode.Any));

        return this;
    }

    /// <summary>
    /// Requires a valid IPv4 address.
    /// </summary>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> Ipv4()
    {
        _propertyRule.AddRule(new IpValidationRule<TRequest, TProperty>(IpMode.Ipv4));

        return this;
    }

    /// <summary>
    /// Requires a valid IPv6 address.
    /// </summary>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> Ipv6()
    {
        _propertyRule.AddRule(new IpValidationRule<TRequest, TProperty>(IpMode.Ipv6));

        return this;
    }

    /// <summary>
    /// Requires a valid MAC address.
    /// </summary>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> MacAddress()
    {
        _propertyRule.AddRule(new FormatValidationRule<TRequest, TProperty>(FormatMode.MacAddress));

        return this;
    }

    /// <summary>
    /// Requires valid JSON text.
    /// </summary>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> Json()
    {
        _propertyRule.AddRule(new FormatValidationRule<TRequest, TProperty>(FormatMode.Json));

        return this;
    }

    /// <summary>
    /// Requires an HTTP or HTTPS URL.
    /// </summary>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> Url()
    {
        _propertyRule.AddRule(new FormatValidationRule<TRequest, TProperty>(FormatMode.Url));

        return this;
    }
}
