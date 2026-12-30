namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Represents an item of a HEIF <c>meta</c> box, with what its <c>infe</c>, <c>ipma</c>, <c>iloc</c> and <c>iref</c> entries
/// declare.
/// </summary>
///
/// <author>Almighty-Shogun</author>
/// <since>Unreleased</since>
internal sealed class HeifItem
{
    /// <summary>
    /// The four-character item type, or an empty string for an <c>infe</c> entry of version 0 or 1.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    public string Type { get; }

    /// <summary>
    /// Indicates whether the item's <c>infe</c> entry hides it.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    public bool IsHidden { get; }

    /// <summary>
    /// The number of cells of a <c>grid</c> item, rows times columns.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    public int TileCount { get; set; }

    /// <summary>
    /// Indicates whether an <c>auxl</c> or <c>thmb</c> reference links the item to an existing master.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    public bool HasMaster { get; set; }

    /// <summary>
    /// The identifiers of the items that a <c>dimg</c> reference makes the inputs of this item, or <c>null</c> without one.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    public uint[]? Inputs { get; set; }

    /// <summary>
    /// Indicates whether an <c>iloc</c> entry describes this <c>grid</c> or <c>iovl</c> item.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    public bool HasLocation { get; set; }

    /// <summary>
    /// Indicates whether an <c>ipma</c> entry describes this item.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    public bool HasAssociations { get; set; }

    /// <summary>
    /// The spatial extent of the item, or <c>null</c> when its properties are not valid.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    public ImageDimensions? Extent { get; set; }

    /// <summary>
    /// The smallest and largest size of the item after its transforms, or <c>null</c> when its properties are not valid.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    public ImageDimensionRange? Size { get; set; }

    /// <summary>
    /// The output size that the data of a <c>grid</c> or <c>iovl</c> item declares, or <c>null</c> when it cannot be read.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    public ImageDimensions? OutputSize { get; set; }

    /// <summary>
    /// The identifiers of the auxiliary items, such as an alpha plane, that an <c>auxl</c> reference links to this item.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    public List<uint> AuxiliaryItemIds { get; } = [];

    /// <summary>
    /// The identifiers of the thumbnails that a <c>thmb</c> reference links to this item.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    public List<uint> ThumbnailItemIds { get; } = [];

    /// <summary>
    /// Indicates whether the item is a <c>grid</c> or <c>iovl</c> item, derived from its inputs.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    public bool IsDerived => Type is "grid" or "iovl";

    /// <summary>
    /// Initializes a new instance of the <see cref="HeifItem"/> class.
    /// </summary>
    ///
    /// <param name="type">The four-character item type, or an empty string for an <c>infe</c> entry of version 0 or 1.</param>
    /// <param name="isHidden">Whether the item's <c>infe</c> entry hides it.</param>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    public HeifItem(string type, bool isHidden)
    {
        Type = type;
        IsHidden = isHidden;
    }
}
