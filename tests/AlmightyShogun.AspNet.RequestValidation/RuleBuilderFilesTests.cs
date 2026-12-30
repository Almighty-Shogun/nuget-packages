using Microsoft.AspNetCore.Http;

namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class RuleBuilderFilesTests
{
    public static TheoryData<object> FileValues => new()
    {
        "",
        FileUpload.Named("a.txt"),
        FileUpload.Empty(),
        FileUpload.Collection(FileUpload.Named("a.txt")),
        new[] { FileUpload.Named("a.txt") },
        new List<IFormFile> { FileUpload.Named("a.txt") },
        Array.Empty<object>()
    };

    public static TheoryData<string> ImageFormats => new()
    {
        "png", "gif87a", "gif89a", "jpeg", "jpeg-progressive", "webp-lossy", "webp-lossless", "webp-extended", "bmp", "bmp-core",
        "tiff-little-endian", "tiff-big-endian", "ico", "avif", "avis", "heic", "heix", "heim", "heis", "hevc", "mif1", "msf1"
    };

    public static TheoryData<object> UploadedValues => new()
    {
        "",
        FileUpload.Named("a.txt"),
        FileUpload.Collection(),
        FileUpload.Collection(FileUpload.Named("a.txt"), FileUpload.Named("b.txt"))
    };

    public static TheoryData<object?, string?> UploadedAttributeValues => new()
    {
        { null, null },
        { FileUpload.Named("a.txt"), null },
        { FileUpload.Empty(), "validation.uploaded(upload)" }
    };

    public static TheoryData<string> DimensionRules => new() { "exact", "min", "max" };

    public static TheoryData<object> NonFileValues => new() { "photo.png", 5, new object[] { FileUpload.Named("a.png") } };

    public static TheoryData<object> EmptyValues => new() { "", FileUpload.Empty("a.gif", "text/plain"), FileUpload.Collection() };

    [Theory]
    [InlineData("file")]
    [InlineData("uploaded")]
    [InlineData("extensions")]
    [InlineData("mimes")]
    [InlineData("mimetypes")]
    [InlineData("image")]
    public async Task Rules_WhenTheValueIsNull_Pass(string ruleName)
    {
        Assert.Null(await ErrorAsync(null, FileRule(ruleName)));
    }

    // An empty sequence that is no non-generic ICollection (a set, a lazy iterator) counts as empty, like an empty array.
    [Theory]
    [InlineData("file", "set")]
    [InlineData("file", "lazy")]
    [InlineData("uploaded", "set")]
    [InlineData("uploaded", "lazy")]
    [InlineData("extensions", "set")]
    [InlineData("extensions", "lazy")]
    [InlineData("mimes", "set")]
    [InlineData("mimes", "lazy")]
    [InlineData("mimetypes", "set")]
    [InlineData("mimetypes", "lazy")]
    [InlineData("image", "set")]
    [InlineData("image", "lazy")]
    [InlineData("dimensions", "set")]
    [InlineData("dimensions", "lazy")]
    [InlineData("mindimensions", "set")]
    [InlineData("mindimensions", "lazy")]
    [InlineData("maxdimensions", "set")]
    [InlineData("maxdimensions", "lazy")]
    public async Task Rules_WhenTheValueIsAnEmptySequence_PassAsEmpty(string ruleName, string sequenceKind)
    {
        object value = sequenceKind is "set" ? new HashSet<int>() : Sequence<int>();

        Assert.Null(await ErrorAsync(value, FileRule(ruleName)));
    }

    [Theory]
    [InlineData("file")]
    [InlineData("uploaded")]
    [InlineData("image")]
    [InlineData("dimensions")]
    public async Task Rules_WhenTheValueIsAnEmptyLazyFileSequence_Pass(string ruleName)
    {
        Assert.Null(await ErrorAsync(Sequence<IFormFile>(), FileRule(ruleName)));
    }

    [Fact]
    public async Task Uploaded_WhenALazySequenceHoldsAnEmptyFile_Fails()
    {
        Assert.Equal("validation.uploaded(value)", await ErrorAsync(Sequence(FileUpload.Empty()), rule => rule.Uploaded()));
    }

    [Fact]
    public async Task Image_WhenALazySequenceHoldsANonImage_Fails()
    {
        IEnumerable<IFormFile> files = Sequence(FileUpload.Create(ImageBytes.Sample("png")), FileUpload.Create(ImageBytes.Ascii("text")));

        Assert.Equal("validation.image", await ErrorAsync(files, rule => rule.Image()));
    }

    [Fact]
    public async Task File_WhenTheValueIsANonEmptySetOfNonFiles_Fails()
    {
        Assert.Equal("validation.file", await ErrorAsync(new HashSet<int> { 1 }, rule => rule.File()));
    }

    [Theory]
    [MemberData(nameof(FileValues))]
    public async Task File_WhenTheValueIsEmptyOrHoldsFiles_Passes(object? value)
    {
        Assert.Null(await ErrorAsync(value, rule => rule.File()));
    }

    [Theory]
    [MemberData(nameof(NonFileValues))]
    public async Task File_WhenTheValueIsNotAFileOrFileCollection_Fails(object value)
    {
        Assert.Equal("validation.file", await ErrorAsync(value, rule => rule.File()));
    }

    [Fact]
    public async Task File_WhenTheAttributeIsUsed_FailsLikeTheFluentRule()
    {
        Assert.Equal("validation.file", await RuleHarness.FieldErrorAsync(new FileAttributeRequest { Document = "a.txt" }, "document"));
    }

    [Fact]
    public async Task Uploaded_WhenASingleFileIsEmpty_FailsWithTheFieldName()
    {
        Assert.Equal("validation.uploaded(value)", await FileErrorAsync(FileUpload.Empty(), rule => rule.Uploaded()));
    }

    [Fact]
    public async Task Uploaded_WhenOneFileInACollectionIsEmpty_Fails()
    {
        FormFileCollection files = FileUpload.Collection(FileUpload.Named("a.txt"), FileUpload.Empty());

        Assert.Equal("validation.uploaded(value)", await ErrorAsync(files, rule => rule.Uploaded()));
    }

    [Fact]
    public async Task Uploaded_WhenAFileArrayHoldsAnEmptyFile_Fails()
    {
        Assert.Equal("validation.uploaded(value)", await ErrorAsync(new[] { FileUpload.Empty() }, rule => rule.Uploaded()));
    }

    [Theory]
    [MemberData(nameof(UploadedValues))]
    public async Task Uploaded_WhenTheValueIsNullOrHoldsOnlyNonEmptyFiles_Passes(object? value)
    {
        Assert.Null(await ErrorAsync(value, rule => rule.Uploaded()));
    }

    [Fact]
    public async Task Uploaded_WhenTheValueIsNotAFile_Fails()
    {
        Assert.Equal("validation.uploaded(value)", await ErrorAsync("a.txt", rule => rule.Uploaded()));
    }

    [Theory]
    [MemberData(nameof(UploadedAttributeValues))]
    public async Task Uploaded_WhenTheAttributeIsUsed_BehavesLikeTheFluentRule(object? value, string? expected)
    {
        Assert.Equal(expected, await RuleHarness.FieldErrorAsync(new FileAttributeRequest { Upload = value }, "upload"));
    }

    [Theory]
    [InlineData("photo.jpg")]
    [InlineData("PHOTO.JPG")]
    [InlineData("a.png")]
    [InlineData("archive.b.png")]
    public async Task Extensions_WhenTheLastExtensionIsAllowed_Passes(string fileName)
    {
        Assert.Null(await FileErrorAsync(FileUpload.Named(fileName), rule => rule.Extensions("jpg", ".PNG")));
    }

    [Theory]
    [InlineData("photo.gif")]
    [InlineData("README")]
    [InlineData("photo.jpg.exe")]
    [InlineData("jpg")]
    public async Task Extensions_WhenTheLastExtensionIsNotAllowed_FailsWithTheConfiguredValues(string fileName)
    {
        string? error = await FileErrorAsync(FileUpload.Named(fileName), rule => rule.Extensions("jpg", ".PNG"));

        Assert.Equal("validation.extensions(jpg, .PNG)", error);
    }

    [Fact]
    public async Task Extensions_WhenTheAllowedExtensionHasTwoParts_NeverMatches()
    {
        string? error = await FileErrorAsync(FileUpload.Named("backup.tar.gz"), rule => rule.Extensions("tar.gz"));

        Assert.Equal("validation.extensions(tar.gz)", error);
    }

    [Fact]
    public async Task Extensions_WhenOneFileInACollectionIsNotAllowed_Fails()
    {
        FormFileCollection files = FileUpload.Collection(FileUpload.Named("a.jpg"), FileUpload.Named("b.gif"));

        Assert.Equal("validation.extensions(jpg)", await ErrorAsync(files, rule => rule.Extensions("jpg")));
    }

    [Fact]
    public async Task Extensions_WhenEveryFileInACollectionIsAllowed_Passes()
    {
        FormFileCollection files = FileUpload.Collection(FileUpload.Named("a.jpg"), FileUpload.Named("b.jpg"));

        Assert.Null(await ErrorAsync(files, rule => rule.Extensions("jpg")));
    }

    [Theory]
    [MemberData(nameof(EmptyValues))]
    public async Task Extensions_WhenTheValueIsEmpty_Passes(object? value)
    {
        Assert.Null(await ErrorAsync(value, rule => rule.Extensions("jpg")));
    }

    [Fact]
    public async Task Extensions_WhenTheValueIsNotAFile_Fails()
    {
        Assert.Equal("validation.extensions(jpg)", await ErrorAsync("a.jpg", rule => rule.Extensions("jpg")));
    }

    [Fact]
    public async Task Extensions_WhenNoExtensionIsGiven_ThrowsOnFirstValidationNamingTheParameter()
    {
        ArgumentOutOfRangeException exception = await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => FileErrorAsync(FileUpload.Named("a.jpg"), rule => rule.Extensions())
        );

        Assert.Equal("extensions", exception.ParamName);
    }

    [Theory]
    [InlineData("a.png", null)]
    [InlineData("a.JPG", null)]
    [InlineData("a.gif", "validation.extensions(jpg, .png)")]
    public async Task Extensions_WhenTheAttributeIsUsed_BehavesLikeTheFluentRule(string fileName, string? expected)
    {
        FileAttributeRequest request = new() { Picture = FileUpload.Named(fileName) };

        Assert.Equal(expected, await RuleHarness.FieldErrorAsync(request, "picture"));
    }

    [Fact]
    public async Task Extensions_WhenTheAttributeHasNoExtension_ThrowsOnFirstValidationNamingTheParameter()
    {
        FileEmptyExtensionsRequest request = new() { Value = FileUpload.Named("a.jpg") };

        ArgumentOutOfRangeException exception = await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => RuleHarness.FieldErrorAsync(request, "value")
        );

        Assert.Equal("extensions", exception.ParamName);
    }

    [Theory]
    [InlineData("image/png")]
    [InlineData("IMAGE/GIF")]
    public async Task Mimes_WhenTheContentTypeMatchesAResolvedType_Passes(string contentType)
    {
        Assert.Null(await FileErrorAsync(FileUpload.Typed(contentType), rule => rule.Mimes("png", "image/gif")));
    }

    [Theory]
    [InlineData("image/jpeg")]
    [InlineData("image/png; charset=binary")]
    [InlineData("")]
    public async Task Mimes_WhenTheContentTypeDoesNotMatch_FailsWithTheConfiguredValues(string contentType)
    {
        string? error = await FileErrorAsync(FileUpload.Typed(contentType), rule => rule.Mimes("png", "image/gif"));

        Assert.Equal("validation.mimes(png, image/gif)", error);
    }

    [Theory]
    [InlineData(".jpg")]
    [InlineData("JPEG")]
    [InlineData("jpg")]
    public async Task Mimes_WhenGivenAnExtension_ResolvesItsMimeType(string extension)
    {
        Assert.Null(await FileErrorAsync(FileUpload.Typed("image/jpeg"), rule => rule.Mimes(extension)));
    }

    [Fact]
    public async Task Mimes_WhenTheContentIsAnImageButTheReportedTypeIsNot_Fails()
    {
        IFormFile file = FileUpload.Create(ImageBytes.Png(1, 1), "a.png", "text/plain");

        Assert.Equal("validation.mimes(png)", await FileErrorAsync(file, rule => rule.Mimes("png")));
    }

    [Fact]
    public async Task Mimes_WhenAnExtensionHasNoKnownMimeType_ThrowsNamingEveryUnknownExtension()
    {
        ArgumentOutOfRangeException exception = await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => FileErrorAsync(FileUpload.Typed("image/png"), rule => rule.Mimes("png", "nope", ".zzz"))
        );

        Assert.Equal("mimes", exception.ParamName);
        Assert.Contains("'nope', '.zzz'", exception.Message);
        Assert.DoesNotContain("'png'", exception.Message);
    }

    [Fact]
    public async Task Mimes_WhenNoValueIsGiven_ThrowsOnFirstValidationNamingTheParameter()
    {
        ArgumentOutOfRangeException exception = await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => FileErrorAsync(FileUpload.Typed("image/png"), rule => rule.Mimes())
        );

        Assert.Equal("mimes", exception.ParamName);
    }

    [Theory]
    [MemberData(nameof(EmptyValues))]
    public async Task Mimes_WhenTheValueIsEmpty_Passes(object? value)
    {
        Assert.Null(await ErrorAsync(value, rule => rule.Mimes("png")));
    }

    [Theory]
    [InlineData("image/png", null)]
    [InlineData("image/gif", null)]
    [InlineData("image/jpeg", "validation.mimes(png, image/gif)")]
    public async Task Mimes_WhenTheAttributeIsUsed_BehavesLikeTheFluentRule(string contentType, string? expected)
    {
        FileAttributeRequest request = new() { Graphic = FileUpload.Typed(contentType) };

        Assert.Equal(expected, await RuleHarness.FieldErrorAsync(request, "graphic"));
    }

    [Fact]
    public async Task Mimes_WhenTheAttributeHasAnUnknownExtension_ThrowsOnFirstValidation()
    {
        FileUnknownMimesRequest request = new() { Value = FileUpload.Typed("image/png") };

        ArgumentOutOfRangeException exception = await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => RuleHarness.FieldErrorAsync(request, "value")
        );

        Assert.Equal("mimes", exception.ParamName);
        Assert.Contains("'nope'", exception.Message);
    }

    [Fact]
    public async Task Mimes_WhenTheAttributeHasNoValue_ThrowsOnFirstValidationNamingTheParameter()
    {
        FileEmptyMimesRequest request = new() { Value = FileUpload.Typed("image/png") };

        ArgumentOutOfRangeException exception = await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => RuleHarness.FieldErrorAsync(request, "value")
        );

        Assert.Equal("mimes", exception.ParamName);
    }

    [Theory]
    [InlineData("image/png")]
    [InlineData("Image/PNG")]
    public async Task MimeTypes_WhenTheContentTypeIsAllowed_Passes(string contentType)
    {
        Assert.Null(await FileErrorAsync(FileUpload.Typed(contentType), rule => rule.MimeTypes("image/png", "image/webp")));
    }

    [Theory]
    [InlineData("image/gif")]
    [InlineData("")]
    public async Task MimeTypes_WhenTheContentTypeIsNotAllowed_FailsWithTheConfiguredValues(string contentType)
    {
        string? error = await FileErrorAsync(FileUpload.Typed(contentType), rule => rule.MimeTypes("image/png", "image/webp"));

        Assert.Equal("validation.mimetypes(image/png, image/webp)", error);
    }

    [Fact]
    public async Task MimeTypes_WhenGivenAnExtension_DoesNotResolveIt()
    {
        Assert.Equal("validation.mimetypes(png)", await FileErrorAsync(FileUpload.Typed("image/png"), rule => rule.MimeTypes("png")));
    }

    [Fact]
    public async Task MimeTypes_WhenOneFileInACollectionIsNotAllowed_Fails()
    {
        FormFileCollection files = FileUpload.Collection(FileUpload.Typed("image/png"), FileUpload.Typed("text/plain"));

        Assert.Equal("validation.mimetypes(image/png)", await ErrorAsync(files, rule => rule.MimeTypes("image/png")));
    }

    [Theory]
    [MemberData(nameof(EmptyValues))]
    public async Task MimeTypes_WhenTheValueIsEmpty_Passes(object? value)
    {
        Assert.Null(await ErrorAsync(value, rule => rule.MimeTypes("image/png")));
    }

    [Fact]
    public async Task MimeTypes_WhenNoValueIsGiven_ThrowsOnFirstValidationNamingTheParameter()
    {
        ArgumentOutOfRangeException exception = await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => FileErrorAsync(FileUpload.Typed("image/png"), rule => rule.MimeTypes())
        );

        Assert.Equal("mimeTypes", exception.ParamName);
    }

    [Theory]
    [InlineData("image/png", null)]
    [InlineData("image/gif", "validation.mimetypes(image/png)")]
    public async Task MimeTypes_WhenTheAttributeIsUsed_BehavesLikeTheFluentRule(string contentType, string? expected)
    {
        FileAttributeRequest request = new() { Scan = FileUpload.Typed(contentType) };

        Assert.Equal(expected, await RuleHarness.FieldErrorAsync(request, "scan"));
    }

    [Fact]
    public async Task MimeTypes_WhenTheAttributeHasNoValue_ThrowsOnFirstValidationNamingTheParameter()
    {
        FileEmptyMimeTypesRequest request = new() { Value = FileUpload.Typed("image/png") };

        ArgumentOutOfRangeException exception = await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => RuleHarness.FieldErrorAsync(request, "value")
        );

        Assert.Equal("mimeTypes", exception.ParamName);
    }

    [Theory]
    [MemberData(nameof(ImageFormats))]
    public async Task Image_WhenTheFileStartsWithASupportedSignature_Passes(string format)
    {
        Assert.Null(await FileErrorAsync(FileUpload.Create(ImageBytes.Sample(format)), rule => rule.Image()));
    }

    [Fact]
    public async Task Image_WhenTheContentIsNotAnImage_FailsWhateverItsNameAndType()
    {
        IFormFile file = FileUpload.Create(ImageBytes.Ascii("not an image at all"), "photo.png", "image/png");

        Assert.Equal("validation.image", await FileErrorAsync(file, rule => rule.Image()));
    }

    [Fact]
    public async Task Image_WhenTheFileIsAnMp4WhoseFirstBoxIs256Bytes_Fails()
    {
        Assert.Equal("validation.image", await FileErrorAsync(FileUpload.Create(Mp4With256ByteFtyp()), rule => rule.Image()));
    }

    [Fact]
    public async Task Image_WhenOneFileInACollectionIsNotAnImage_Fails()
    {
        FormFileCollection files = FileUpload.Collection(
            FileUpload.Create(ImageBytes.Sample("png")),
            FileUpload.Create(ImageBytes.Ascii("text file"))
        );

        Assert.Equal("validation.image", await ErrorAsync(files, rule => rule.Image()));
    }

    [Fact]
    public async Task Image_WhenEveryFileInACollectionIsAnImage_Passes()
    {
        FormFileCollection files = FileUpload.Collection(
            FileUpload.Create(ImageBytes.Sample("png")),
            FileUpload.Create(ImageBytes.Sample("heic"))
        );

        Assert.Null(await ErrorAsync(files, rule => rule.Image()));
    }

    [Theory]
    [MemberData(nameof(EmptyValues))]
    public async Task Image_WhenTheValueIsEmpty_Passes(object? value)
    {
        Assert.Null(await ErrorAsync(value, rule => rule.Image()));
    }

    [Fact]
    public async Task Image_WhenTheValueIsNotAFile_Fails()
    {
        Assert.Equal("validation.image", await ErrorAsync("photo.png", rule => rule.Image()));
    }

    [Theory]
    [InlineData("gif89a", null)]
    [InlineData("mp4", "validation.image")]
    public async Task Image_WhenTheAttributeIsUsed_BehavesLikeTheFluentRule(string format, string? expected)
    {
        byte[] content = format is "mp4" ? Mp4With256ByteFtyp() : ImageBytes.Sample(format);

        Assert.Equal(expected, await RuleHarness.FieldErrorAsync(new FileAttributeRequest { Photo = FileUpload.Create(content) }, "photo"));
    }

    [Fact]
    public async Task Dimensions_WhenTheImageHasTheExactSize_Passes()
    {
        Assert.Null(await FileErrorAsync(FileUpload.Create(ImageBytes.Png(2, 3)), rule => rule.Dimensions(2, 3)));
    }

    [Theory]
    [InlineData(3, 2)]
    [InlineData(2, 4)]
    [InlineData(1, 3)]
    public async Task Dimensions_WhenTheImageSizeDiffers_Fails(int width, int height)
    {
        string? error = await FileErrorAsync(FileUpload.Create(ImageBytes.Png(width, height)), rule => rule.Dimensions(2, 3));

        Assert.Equal("validation.dimensions", error);
    }

    [Theory]
    [InlineData(2, 3)]
    [InlineData(5, 5)]
    [InlineData(2, 10)]
    public async Task MinDimensions_WhenTheImageIsAtLeastTheSize_Passes(int width, int height)
    {
        Assert.Null(await FileErrorAsync(FileUpload.Create(ImageBytes.Gif(width, height)), rule => rule.MinDimensions(2, 3)));
    }

    [Theory]
    [InlineData(1, 3)]
    [InlineData(2, 2)]
    public async Task MinDimensions_WhenTheImageIsSmallerInOneDirection_Fails(int width, int height)
    {
        string? error = await FileErrorAsync(FileUpload.Create(ImageBytes.Gif(width, height)), rule => rule.MinDimensions(2, 3));

        Assert.Equal("validation.dimensions", error);
    }

    [Theory]
    [InlineData(2, 3)]
    [InlineData(1, 1)]
    public async Task MaxDimensions_WhenTheImageIsAtMostTheSize_Passes(int width, int height)
    {
        Assert.Null(await FileErrorAsync(FileUpload.Create(ImageBytes.Jpeg(width, height)), rule => rule.MaxDimensions(2, 3)));
    }

    [Theory]
    [InlineData(3, 3)]
    [InlineData(2, 4)]
    public async Task MaxDimensions_WhenTheImageIsLargerInOneDirection_Fails(int width, int height)
    {
        string? error = await FileErrorAsync(FileUpload.Create(ImageBytes.Jpeg(width, height)), rule => rule.MaxDimensions(2, 3));

        Assert.Equal("validation.dimensions", error);
    }

    [Theory]
    [MemberData(nameof(DimensionRules))]
    public async Task DimensionRules_WhenTheDimensionsCannotBeRead_Fail(string ruleName)
    {
        IFormFile file = FileUpload.Create(ImageBytes.Ascii("GIF89a"), "photo.gif", "image/gif");

        Assert.Equal("validation.dimensions", await FileErrorAsync(file, DimensionRule(ruleName)));
    }

    [Theory]
    [MemberData(nameof(DimensionRules))]
    public async Task DimensionRules_WhenTheValueIsEmpty_Pass(string ruleName)
    {
        Assert.Null(await FileErrorAsync(null, DimensionRule(ruleName)));
        Assert.Null(await FileErrorAsync(FileUpload.Empty(), DimensionRule(ruleName)));
    }

    [Fact]
    public async Task Dimensions_WhenTheValueIsNotAFile_Fails()
    {
        Assert.Equal("validation.dimensions", await ErrorAsync("photo.png", rule => rule.Dimensions(1, 1)));
    }

    [Fact]
    public async Task Dimensions_WhenOneFileInACollectionHasAnotherSize_Fails()
    {
        FormFileCollection files = FileUpload.Collection(FileUpload.Create(ImageBytes.Png(2, 3)), FileUpload.Create(ImageBytes.Png(3, 3)));

        Assert.Equal("validation.dimensions", await ErrorAsync(files, rule => rule.Dimensions(2, 3)));
    }

    [Fact]
    public async Task Dimensions_WhenEveryFileInACollectionHasTheSize_Passes()
    {
        FormFileCollection files = FileUpload.Collection(FileUpload.Create(ImageBytes.Png(2, 3)), FileUpload.Create(ImageBytes.Bmp(2, 3)));

        Assert.Null(await ErrorAsync(files, rule => rule.Dimensions(2, 3)));
    }

    [Fact]
    public async Task Dimensions_WhenTheIconImagesHaveDifferentSizes_Fails()
    {
        byte[] icon = ImageBytes.Icon(new IconImage(16, 16, ImageBytes.Png(16, 16)), new IconImage(32, 32, ImageBytes.Png(32, 32)));

        Assert.Equal("validation.dimensions", await FileErrorAsync(FileUpload.Create(icon), rule => rule.Dimensions(32, 32)));
    }

    [Fact]
    public async Task Dimensions_WhenEveryIconImageHasTheSize_Passes()
    {
        byte[] icon = ImageBytes.Icon(new IconImage(32, 32, ImageBytes.Png(32, 32)), new IconImage(32, 32, ImageBytes.IconBitmap(32, 64)));

        Assert.Null(await FileErrorAsync(FileUpload.Create(icon), rule => rule.Dimensions(32, 32)));
    }

    [Fact]
    public async Task MinDimensions_WhenOneTiffPageIsSmaller_Fails()
    {
        byte[] tiff = ImageBytes.TiffPages(true, new(8, 8), new(100, 100));

        Assert.Equal("validation.dimensions", await FileErrorAsync(FileUpload.Create(tiff), rule => rule.MinDimensions(50, 50)));
    }

    // Some ImageMagick versions decode a bitmap whose entry sizes are 0 at 256 x 256, whatever its header says.
    [Fact]
    public async Task MinDimensions_WhenAnIconBitmapEntryIs0By0_CountsItAs256()
    {
        byte[] icon = ImageBytes.Icon(new IconImage(0, 0, ImageBytes.IconBitmap(1024, 2048)));

        Assert.Equal("validation.dimensions", await FileErrorAsync(FileUpload.Create(icon), rule => rule.MinDimensions(1000, 1000)));
        Assert.Null(await FileErrorAsync(FileUpload.Create(icon), rule => rule.MaxDimensions(1024, 1024)));
    }

    [Fact]
    public async Task MinDimensions_WhenOneIconImageIsSmaller_Fails()
    {
        byte[] icon = ImageBytes.Icon(new IconImage(16, 16, ImageBytes.Png(16, 16)), new IconImage(32, 32, ImageBytes.Png(32, 32)));

        Assert.Equal("validation.dimensions", await FileErrorAsync(FileUpload.Create(icon), rule => rule.MinDimensions(20, 20)));
    }

    [Theory]
    [InlineData(100, 100, true)]
    [InlineData(99, 100, false)]
    [InlineData(100, 99, false)]
    public async Task MaxDimensions_WhenTheTiffHasSeveralPages_ComparesTheLargest(int width, int height, bool passes)
    {
        byte[] tiff = ImageBytes.TiffPages(false, new(8, 100), new(100, 8));

        string? error = await FileErrorAsync(FileUpload.Create(tiff), rule => rule.MaxDimensions(width, height));

        Assert.Equal(passes ? null : "validation.dimensions", error);
    }

    // 256 x 256 tiles are a writer's default for a small page, so a 100 x 100 TIFF keeps its size; 1024 x 1024 tiles count.
    [Theory]
    [InlineData(256u, "exact", null)]
    [InlineData(256u, "max", null)]
    [InlineData(1024u, "exact", "validation.dimensions")]
    [InlineData(1024u, "max", "validation.dimensions")]
    public async Task DimensionRules_WhenATiffPageIsTiled_CountOnlyAnUnusuallyLargeTile(uint tileSize, string ruleName, string? expected)
    {
        byte[] content = ImageBytes.Concat(
            ImageBytes.TiffHeader(true, 8),
            ImageBytes.TiffDirectory(
                true,
                ImageBytes.TiffEntry(true, 256, 3, 1, 100),
                ImageBytes.TiffEntry(true, 257, 3, 1, 100),
                ImageBytes.TiffEntry(true, 322, 3, 1, tileSize),
                ImageBytes.TiffEntry(true, 323, 3, 1, tileSize)
            )
        );

        Action<RuleBuilder<Field<IFormFile>, IFormFile?>> rule = ruleName is "exact"
            ? builder => builder.Dimensions(100, 100)
            : builder => builder.MaxDimensions(200, 200);

        Assert.Equal(expected, await FileErrorAsync(FileUpload.Create(content), rule));
    }

    // A decoder decodes the 20000 x 20000 tile at its full size, though the grid's 1024 x 768 canvas fits the 1100 x 1100 limit.
    [Theory]
    [InlineData("max", "validation.dimensions")]
    [InlineData("min", null)]
    [InlineData("exact", "validation.dimensions")]
    public async Task DimensionRules_WhenAHeifGridTileIsLargerThanItsCanvas_CheckBothSizes(string ruleName, string? expected)
    {
        byte[] grid = ImageBytes.Grid(1024, 768);

        byte[] content = ImageBytes.Concat(
            ImageBytes.Ftyp("avif"),
            ImageBytes.Meta(
                ImageBytes.Pitm(1),
                ImageBytes.Iinf(ImageBytes.Infe(1, "grid"), ImageBytes.Infe(2, "av01", true)),
                ImageBytes.Box(
                    "iprp",
                    ImageBytes.Box("ipco", ImageBytes.Ispe(1024, 768), ImageBytes.Ispe(20_000, 20_000)),
                    ImageBytes.Ipma(ImageBytes.IpmaEntry(1, 0x81), ImageBytes.IpmaEntry(2, 0x82))
                ),
                ImageBytes.Iref(false, ImageBytes.Dimg(1, 2, 2)),
                ImageBytes.Iloc(1, 1, 0, (uint)grid.Length),
                ImageBytes.Box("idat", grid)
            )
        );

        Action<RuleBuilder<Field<IFormFile>, IFormFile?>> rule = ruleName switch
        {
            "max" => builder => builder.MaxDimensions(1100, 1100),
            "min" => builder => builder.MinDimensions(1024, 768),
            _ => builder => builder.Dimensions(1024, 768)
        };

        Assert.Equal(expected, await FileErrorAsync(FileUpload.Create(content), rule));
    }

    // A decoder decodes the whole 20000 x 20000 coded image before it crops it to 100 x 100.
    [Theory]
    [InlineData("max", "validation.dimensions")]
    [InlineData("min", null)]
    [InlineData("exact", "validation.dimensions")]
    public async Task DimensionRules_WhenAHeifIsCroppedFromALargeImage_CheckBothSizes(string ruleName, string? expected)
    {
        byte[] content = ImageBytes.Concat(
            ImageBytes.Ftyp("avif"),
            ImageBytes.Meta(
                ImageBytes.Pitm(1),
                ImageBytes.Iinf(ImageBytes.Infe(1, "av01")),
                ImageBytes.Box(
                    "iprp",
                    ImageBytes.Box("ipco", ImageBytes.Ispe(20_000, 20_000), ImageBytes.Clap(100, 1, 100, 1)),
                    ImageBytes.Ipma(ImageBytes.IpmaEntry(1, 0x81, 0x82))
                )
            )
        );

        Action<RuleBuilder<Field<IFormFile>, IFormFile?>> rule = ruleName switch
        {
            "max" => builder => builder.MaxDimensions(1000, 1000),
            "min" => builder => builder.MinDimensions(100, 100),
            _ => builder => builder.Dimensions(100, 100)
        };

        Assert.Equal(expected, await FileErrorAsync(FileUpload.Create(content), rule));
    }

    // RV-1: a 64-bit box size near long.MaxValue made offset + size overflow and the slice throw, so the request ended in a 500.
    [Theory]
    [MemberData(nameof(DimensionRules))]
    public async Task DimensionRules_WhenAnAvifBoxHasAnOversizedLargeSize_FailValidationInsteadOfThrowing(string ruleName)
    {
        IFormFile file = FileUpload.Create(AvifWithOversizedBox(), "photo.avif", "image/avif");

        Assert.Equal("validation.dimensions", await FileErrorAsync(file, DimensionRule(ruleName)));
    }

    [Fact]
    public async Task DimensionAttributes_WhenAnAvifBoxHasAnOversizedLargeSize_FailValidationInsteadOfThrowing()
    {
        FileAttributeRequest request = new()
        {
            Exact = FileUpload.Create(AvifWithOversizedBox()),
            Large = FileUpload.Create(AvifWithOversizedBox()),
            Small = FileUpload.Create(AvifWithOversizedBox())
        };

        IReadOnlyDictionary<string, string?> errors = await RuleHarness.ErrorsAsync(request);

        Assert.Equal("validation.dimensions", errors["exact"]);
        Assert.Equal("validation.dimensions", errors["large"]);
        Assert.Equal("validation.dimensions", errors["small"]);
    }

    [Fact]
    public async Task DimensionAttributes_WhenTheImagesFit_ReportNoErrors()
    {
        FileAttributeRequest request = new()
        {
            Exact = FileUpload.Create(ImageBytes.Png(2, 3)),
            Large = FileUpload.Create(ImageBytes.Png(4, 4)),
            Small = FileUpload.Create(ImageBytes.Png(1, 1))
        };

        Assert.Empty(await RuleHarness.ErrorsAsync(request));
    }

    [Fact]
    public async Task DimensionAttributes_WhenTheImagesDoNotFit_FailLikeTheFluentRules()
    {
        FileAttributeRequest request = new()
        {
            Exact = FileUpload.Create(ImageBytes.Png(3, 2)),
            Large = FileUpload.Create(ImageBytes.Png(1, 4)),
            Small = FileUpload.Create(ImageBytes.Png(3, 1))
        };

        IReadOnlyDictionary<string, string?> errors = await RuleHarness.ErrorsAsync(request);

        Assert.Equal("validation.dimensions", errors["exact"]);
        Assert.Equal("validation.dimensions", errors["large"]);
        Assert.Equal("validation.dimensions", errors["small"]);
    }

    private static Action<RuleBuilder<Field<object>, object?>> FileRule(string ruleName) => ruleName switch
    {
        "file" => rule => rule.File(),
        "uploaded" => rule => rule.Uploaded(),
        "extensions" => rule => rule.Extensions("jpg"),
        "mimes" => rule => rule.Mimes("jpg"),
        "mimetypes" => rule => rule.MimeTypes("image/jpeg"),
        "image" => rule => rule.Image(),
        "dimensions" => rule => rule.Dimensions(1, 1),
        "mindimensions" => rule => rule.MinDimensions(1, 1),
        _ => rule => rule.MaxDimensions(1, 1)
    };

    private static IEnumerable<T> Sequence<T>(params T[] items)
    {
        foreach (T item in items)
        {
            yield return item;
        }
    }

    private static Action<RuleBuilder<Field<IFormFile>, IFormFile?>> DimensionRule(string ruleName) => ruleName switch
    {
        "exact" => rule => rule.Dimensions(1, 1),
        "min" => rule => rule.MinDimensions(1, 1),
        _ => rule => rule.MaxDimensions(10_000, 10_000)
    };

    // An ftyp box, then a box whose 64-bit size is long.MaxValue: about 48 bytes, the size of the reported attack.
    private static byte[] AvifWithOversizedBox()
        => ImageBytes.Concat(ImageBytes.Ftyp("avif"), ImageBytes.LargeBoxHeader("meta", long.MaxValue), new byte[16]);

    // An MP4 whose ftyp box is 256 bytes long, so it starts 00 00 01 00 like an ICO file.
    private static byte[] Mp4With256ByteFtyp() => ImageBytes.Concat(
        ImageBytes.BigEndian32(256),
        ImageBytes.Ascii("ftypisom"),
        ImageBytes.BigEndian32(512),
        ImageBytes.Ascii("isomiso2avc1mp41"),
        new byte[224]
    );

    private static Task<string?> FileErrorAsync(IFormFile? file, Action<RuleBuilder<Field<IFormFile>, IFormFile?>> rules)
        => RuleHarness.ErrorAsync(new Field<IFormFile> { Value = file }, request => request.Value, rules);

    private static Task<string?> ErrorAsync(object? value, Action<RuleBuilder<Field<object>, object?>> rules)
        => RuleHarness.ErrorAsync(new Field<object> { Value = value }, request => request.Value, rules);
}
