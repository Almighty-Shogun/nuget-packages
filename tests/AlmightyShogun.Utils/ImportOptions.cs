using System.ComponentModel.DataAnnotations;

namespace AlmightyShogun.Utils.Tests;

public sealed class ImportOptions
{
    [Required]
    public string? Name { get; set; }

    [Range(1, 100)]
    public int BatchSize { get; set; } = 10;
}
