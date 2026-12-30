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

Requires the uploaded file to be an image, decided by the bytes it opens with rather than by its name or content type; an ISO base media file counts when its major brand or any compatible brand in its `ftyp` box is a recognized image brand, and that box has a 64-bit size or a 32-bit size below 256, as the bytes of a larger 32-bit size can form an ICO or WBMP header that a decoder such as SkiaSharp checks first. PNG, GIF, JPEG, WebP, BMP, TIFF, ICO, AVIF, and HEIC are recognized, along with the generic HEIF brands `mif1` and `msf1`; anything else is rejected, so a file named `photo.png` holding arbitrary content does not pass. A BMP must also have a DIB header of a known size, so text that starts with `BM` is not an image.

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

Dimensions are read from the header of a PNG, GIF, JPEG, WebP, BMP, TIFF, ICO, AVIF, or HEIC/HEIF file within its first 1 MiB, and a file whose dimensions cannot be read fails. The dimension rules check the sizes the file declares and do not decode the image, so an application that decodes uploads should also set a size limit in its decoder. They check the stored size and ignore the EXIF or TIFF Orientation tag; only the HEIF `irot` property is applied. For an AVIF or HEIC file, the reader also reads the header of each top-level box after that first 1 MiB, for a WebP the header of each top-level chunk, and for a BMP the two bytes after its pixel data or embedded ICC profile.

An ICO is read from the PNG or BMP header of each image, and fails when one of those headers does not match the icon directory. An image that a decoder takes for a PNG without its full signature, because its bytes 12 to 16 are `IHDR` or it starts with the first four signature bytes, also counts the size in that `IHDR`. A bitmap image whose width or height byte in the icon directory is 0 also counts 256 on that axis in the smallest size, as some ImageMagick versions decode such an entry at 256 on that axis whatever its header says; a PNG image counts only the size in its `IHDR`. A bitmap image whose width or height byte in the icon directory is neither 0 nor its own size, such as the low byte that some writers store for an image larger than 255, gives no dimensions. A TIFF is read from each of its pages, and fails with more than 64 pages, with sub-image directories, or with Photoshop layers (tag 37724), which a decoder reads at their own size; a tile side counts in the largest size when it is larger than both 512 and the page side rounded up to a multiple of 16. A RowsPerStrip value larger than the page height counts as the height in the largest size, because a decoder allocates each strip at that many rows; ImageSharp reads a missing tag or a value of 2147483647 or more as the page height for a chunky page, but as 2147483647 rows for a planar page (PlanarConfiguration 2). A TIFF fails with a RowsPerStrip value of 0, an unknown planar configuration, or a compression other than none (1), CCITT (2, 3 and 4), LZW (5), JPEG (7), Deflate (8 and 32946), PackBits (32773), LERC (34887) and WebP (50001): other codecs, such as old-style JPEG (6), JBIG (34661), JPEG 2000 (33003, 33005 and 34712), JPEG XL (50002), LZMA (34925) and ZSTD (50000), size their buffers from the data they decode rather than from the strip or tile. With JPEG (7) or WebP (50001) compression, which a decoder decodes at the size of the image embedded in each strip or tile, every strip or tile must start within the first 1 MiB, overlap no other strip or tile in any storage order, and start with a JPEG frame header or a `VP8 ` or `VP8L` WebP chunk no larger than that strip or tile; such a TIFF fails when it is planar, has more than 1024 strips or tiles, or has offset and byte count tags that do not hold one value for each of them. ImageSharp merges the tags of a page's Exif (34665) and GPS (34853) directories, and of the directories they point at, into the page, so a TIFF also fails when such a directory lies outside the first 1 MiB, is malformed or read twice, nests deeper or points at more directories than ImageSharp follows (8 rounds of 8 pointers), or holds a size, compression, RowsPerStrip, PlanarConfiguration, strip or tile tag. The page, Exif and GPS directories together may hold at most one entry for every 12 bytes of the first 1 MiB, so directories that overlap to make the reader check the same bytes again and again fail. Likewise, the JPEG and WebP strips and tiles that all pages read may together span at most the bytes read, so pages that share a strip fail when they read more bytes than that in total. A JPEG fails when a marker other than a table, application, comment or restart marker comes before its frame header, also `TEM` (0x01), after which ImageSharp reads a segment length that the marker does not have. It also fails when the tables of a `DAC` or `DHT` segment before the frame header do not fill that segment exactly, as ImageSharp then reads them past its end.

A BMP fails with compression 4 (JPEG) or 5 (PNG), whose embedded image a decoder reads at its own size, with an OS/2 core header whose width or height is 32768 or more, which decoders read differently, and when a second bitmap follows its pixel data, marked by `BA`, `BM`, `IC`, `PI`, `CI` or `CP` in any letter case. Its pixel data starts at its pixel data offset, or at the end of its DIB header when that offset points inside the header. Run-length pixel data (compression 1 or 2) is followed to where a decoder stops reading it, and fails when it is malformed or does not end within the first 1 MiB; other compressed pixel data fails when any bytes follow its pixel data offset, because its end is unknown without decoding it. When an embedded ICC profile follows the pixel data, the second bitmap is looked for after the profile. When the pixel data ends past the first 1 MiB, the reader seeks to the bytes after it, and an upload stream that cannot seek fails.

A GIF is read block by block up to its trailer, and fails when a frame lies outside its logical screen. Each extension is read by its label, and the GIF fails on a layout that a decoder could read differently: a graphic control extension must hold one 4-byte sub-block, an application extension must start with an 11-byte block and a plain text extension with a 12-byte block, and an extension with another label or an empty first sub-block fails. As ImageSharp reads a first application sub-block of 3 bytes as a loop count without its terminator, and XMP data up to its first 0 byte and one byte more, a GIF also fails when such a sub-block has another sub-block after it, or when XMP data holds more than 256 bytes before its first 0 byte and the block terminator does not follow that byte, as it does after the XMP magic trailer. SkiaSharp 2.x reads at least 3 bytes from every sub-block of a `NETSCAPE2.0` or `ANIMEXTS1.0` extension, so a sub-block of 1 or 2 bytes there fails. The LZW data of each frame is followed to the sub-block in which a decoder has every pixel; the GIF fails when that data is malformed, has an LZW minimum code size below 2 or above 11, or ends before the last pixel, or when a later sub-block of the frame holds a `,` (0x2C) or `!` (0x21) byte, which a decoder reads as the start of another block. libvips decodes a GIF whose logical screen is 640 × 480, 640 × 512, 800 × 600, 1024 × 768, 1280 × 1024 or 1600 × 1200, or has a side larger than 2048, at the extent of its first frame, its offset plus its size, so that extent is the smallest size of such a GIF. A WebP fails when its first chunk is not `VP8 `, `VP8L` or a `VP8X` chunk of exactly 10 bytes. With a `VP8X` canvas, a still image fails when its image chunk has another size, and an animation fails when a frame lies outside the canvas or an `ANMF` chunk holds more than its frame header, an optional `ALPH` chunk and one image chunk of the frame size. Every top-level chunk header is read to the end of the file, also past the end of the RIFF container, as ImageSharp reads them and decodes the last image chunk: a WebP fails with more than 1024 chunks, with a chunk that runs past the end of the file, or with an odd-sized `VP8 ` chunk that more bytes follow, as ImageSharp skips no pad byte after it. A still image fails with a second `VP8 ` or `VP8L` chunk or with an `ANIM` or `ANMF` chunk. An animation needs exactly one `ANIM` chunk of 6 bytes, and fails with any chunk other than `ICCP`, `EXIF` and `XMP ` before it, or other than `ANMF`, `EXIF` and `XMP ` after it, because ImageSharp skips no other chunk there. Past the first 1 MiB the reader seeks to each chunk header, and an upload stream that cannot seek fails.

An AVIF or HEIC file is read from its container without decoding the image. It reports the size of its primary item, which for a grid or overlay is the output size, cropped by the primary item's `clap` property and with width and height swapped when its `irot` property rotates it by 90 or 270 degrees, in the order the file lists them; with a crop, the largest size is the uncropped image and the smallest the cropped one. The inputs of a grid or overlay, also of a nested one, and every auxiliary image or thumbnail that is linked to the primary item or to one of those inputs, such as an alpha plane, count in the largest size, as libvips decodes the primary item's thumbnail at its own size; a thumbnail that is not an AV1, HEVC, grid or overlay image reports no dimensions. Every other top-level image, an item that is not hidden and is neither a thumbnail nor an auxiliary image of an existing item, counts in both sizes; `Exif`, `mime` and `uri ` metadata items do not count. An image sequence, a file with a movie box or a second metadata box, a primary item or other top-level image that is scaled by `iscl` or is not an AV1, HEVC, grid or overlay image, and a grid or overlay whose data lies past the bytes read or whose inputs cannot be read report no dimensions, so they fail.

A TIFF larger than 1 MiB whose image file directories come after the image data, a GIF whose trailer lies past that first 1 MiB, an animated WebP that ends past it, and an AVIF or HEIC file whose metadata box ends past it report no dimensions, so they fail.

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
