namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Defines supported format validation modes.
/// </summary>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal enum FormatMode
{
    /// <summary>
    /// Requires a valid email address format.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    Email,

    /// <summary>
    /// Requires a valid HTTP or HTTPS URL.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    Url,

    /// <summary>
    /// Requires valid JSON text.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    Json,

    /// <summary>
    /// Requires a valid UUID format.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    Uuid,

    /// <summary>
    /// Requires a valid ULID format.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    Ulid,

    /// <summary>
    /// Requires a valid hexadecimal color format.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    HexColor,

    /// <summary>
    /// Requires a valid MAC address format.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    MacAddress
}
