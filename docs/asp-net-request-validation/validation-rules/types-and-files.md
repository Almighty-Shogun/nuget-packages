# Types and Files Rules

Type and file rules validate the runtime shape of the bound value. Apart from [`String`](#string) and [`Boolean`](#boolean), they pass `null` and empty values, including a single zero-length file, which only [`Uploaded`](#uploaded) rejects. File rules accept one `IFormFile` or a collection of them, every file in a collection having to pass, and a rule given an empty value list throws an `ArgumentOutOfRangeException` when the rules are built.

## String

Requires a string or `null`. Any other type fails, even when empty.

::: code-group

```csharp [Attribute.cs]
[String]
```

```csharp [FluentRule.cs]
RuleFor(x => x.DisplayName)
    .String();
```

:::

## Array

Requires an enumerable value that is not a string.

::: code-group

```csharp [Attribute.cs]
[Array]
```

```csharp [FluentRule.cs]
RuleFor(x => x.Tags)
    .Array();
```

:::

## List

Requires an array, or a value implementing `IList`, `IList<T>`, or `IReadOnlyList<T>`.

::: code-group

```csharp [Attribute.cs]
[List]
```

```csharp [FluentRule.cs]
RuleFor(x => x.Items)
    .List();
```

:::

## Boolean

Requires a `bool`, or a string that `bool.TryParse` accepts, which is `true` or `false` in any case without surrounding whitespace; `1` and `yes` fail. `null`, an empty string, and an empty collection pass.

::: code-group

```csharp [Attribute.cs]
[Boolean]
```

```csharp [FluentRule.cs]
RuleFor(x => x.Enabled)
    .Boolean();
```

:::

## Enum

Requires the value to name a member the enum actually defines. The enum's own type, a case-sensitive member name, a numeric string, and an integral value all qualify; anything else fails rather than being converted first, so a `bool` or a fractional number does not pass. Without an enum type the rule uses the property type, so on a property that is not an enum every non-empty value fails.

::: code-group

```csharp [Attribute.cs]
[Enum(Type? enumType = null)]
[Enum<TEnum>]

[Enum]
[Enum(typeof(DayOfWeek))]
[Enum<OrderStatus>]
```

```csharp [FluentRule.cs]
RuleFor(x => x.Status)
    .Enum<OrderStatus>();
```

:::

## File

Requires an `IFormFile` or a collection of them.

::: code-group

```csharp [Attribute.cs]
[File]
```

```csharp [FluentRule.cs]
RuleFor(x => x.Avatar)
    .File();
```

:::

## Uploaded

Requires every uploaded file to be non-empty. A zero-length file fails, alone or inside a collection, while `null` and an empty collection pass.

::: code-group

```csharp [Attribute.cs]
[Uploaded]
```

```csharp [FluentRule.cs]
RuleFor(x => x.Avatar)
    .Uploaded();
```

:::

## Extensions

Allows only files whose last extension is one of the provided extensions (so `tar.gz` never matches `x.tar.gz`), compared case-insensitively, with or without a leading dot.

::: code-group

```csharp [Attribute.cs]
[Extensions(params string[] extensions)]

[Extensions("jpg", "png", "webp")]
```

```csharp [FluentRule.cs]
RuleFor(x => x.Avatar)
    .Extensions("jpg", "png", "webp");
```

:::

## Mimes

Allows only files whose client-reported `Content-Type` matches one of the provided values, without reading the file. A value containing `/` is taken as a MIME type, and any other value as a file extension resolved to its MIME type; an extension with no known MIME type throws an `ArgumentOutOfRangeException` naming it when the rules are built.

::: code-group

```csharp [Attribute.cs]
[Mimes(params string[] mimes)]

[Mimes("jpg", "jpeg", "png", "webp")]
```

```csharp [FluentRule.cs]
RuleFor(x => x.Avatar)
    .Mimes("jpg", "jpeg", "png", "webp");
```

:::

## MimeTypes

Allows only files whose client-reported `Content-Type` equals one of the provided MIME types, compared case-insensitively, without reading the file.

::: code-group

```csharp [Attribute.cs]
[MimeTypes(params string[] mimeTypes)]

[MimeTypes("image/jpeg", "image/png", "image/webp")]
```

```csharp [FluentRule.cs]
RuleFor(x => x.Avatar)
    .MimeTypes("image/jpeg", "image/png", "image/webp");
```

:::

## Image

Requires the uploaded file to be an image, decided by the bytes it opens with rather than by its name or content type; an ISO base media file counts when its major brand or any compatible brand in its `ftyp` box is a recognized image brand. PNG, GIF, JPEG, WebP, BMP, TIFF, ICO, AVIF, and HEIC are recognized, along with the generic HEIF brands `mif1` and `msf1`; anything else is rejected, so a file named `photo.png` holding arbitrary content does not pass.

::: code-group

```csharp [Attribute.cs]
[Image]
```

```csharp [FluentRule.cs]
RuleFor(x => x.Avatar)
    .Image();
```

:::

## Dimensions

Requires the uploaded image to match the exact width and height. An ICO or TIFF with several images or pages passes only when every one of them has that size.

Dimensions are read from the header of a PNG, GIF, JPEG, WebP, BMP, TIFF, ICO, AVIF, or HEIC/HEIF file within its first 1 MiB, and a file whose dimensions cannot be read fails. For an AVIF or HEIC file, the reader also reads the header of each top-level box after that first 1 MiB.

An ICO is read from the PNG or BMP header of each image, and fails when one of those headers does not match the icon directory. A TIFF is read from each of its pages, and fails with more than 64 pages or with sub-image directories.

An AVIF or HEIC file is read from its container without decoding the image. It reports the size of its primary item, which for a grid or overlay is the output size, cropped by the primary item's `clap` property and with width and height swapped when its `irot` property rotates it by 90 or 270 degrees, in the order the file lists them; with a crop, the largest size is the uncropped image and the smallest the cropped one. An image sequence, a file with a movie box or a second metadata box, a primary item that is scaled by `iscl` or is not an AV1, HEVC, grid or overlay image, and a grid or overlay whose data lies past the bytes read report no dimensions, so they fail.

A TIFF larger than 1 MiB whose image file directories come after the image data, and an AVIF or HEIC file whose metadata box ends past that first 1 MiB, report no dimensions, so they fail.

::: code-group

```csharp [Attribute.cs]
[Dimensions(int width, int height)]

[Dimensions(512, 512)]
```

```csharp [FluentRule.cs]
RuleFor(x => x.Avatar)
    .Dimensions(512, 512);
```

:::

## MinDimensions

Requires the uploaded image to be at least the provided width and height, read as for [`Dimensions`](#dimensions). An ICO or TIFF is compared by the smallest width and the smallest height of its images or pages.

::: code-group

```csharp [Attribute.cs]
[MinDimensions(int width, int height)]

[MinDimensions(512, 512)]
```

```csharp [FluentRule.cs]
RuleFor(x => x.Avatar)
    .MinDimensions(512, 512);
```

:::

## MaxDimensions

Requires the uploaded image to be no larger than the provided width and height, read as for [`Dimensions`](#dimensions). An ICO or TIFF is compared by the largest width and the largest height of its images or pages.

::: code-group

```csharp [Attribute.cs]
[MaxDimensions(int width, int height)]

[MaxDimensions(1024, 1024)]
```

```csharp [FluentRule.cs]
RuleFor(x => x.Avatar)
    .MaxDimensions(1024, 1024);
```

:::
