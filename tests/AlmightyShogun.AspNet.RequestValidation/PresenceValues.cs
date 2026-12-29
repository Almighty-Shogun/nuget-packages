using Microsoft.AspNetCore.Http;

namespace AlmightyShogun.AspNet.RequestValidation.Tests;

// Empty and filled non-text values. HashSet<T> and the lazy sequences are no non-generic ICollection, so they cover the
// enumerable path; FormFileCollection is what model binding gives an IFormFileCollection.
public static class PresenceValues
{
    public static TheoryData<object> Empty =>
    [
        new List<string>(),
        Array.Empty<int>(),
        new Dictionary<string, int>(),
        new HashSet<string>(),
        new FormFileCollection(),
        (object)Enumerable.Empty<int>().Where(number => number > 0),
        (object)Iterate(),
        CreateFile(0)
    ];

    public static TheoryData<object> Filled =>
    [
        new List<string> { "a" },
        new[] { 1 },
        new Dictionary<string, int> { ["a"] = 1 },
        new HashSet<string> { "a" },
        new FormFileCollection { CreateFile(3) },
        (object)new[] { 1 }.Where(number => number > 0),
        (object)Iterate(1),
        CreateFile(3)
    ];

    public static FormFile CreateFile(int length) => new(new MemoryStream(new byte[length]), 0, length, "file", "file.txt");

    private static IEnumerable<int> Iterate(params int[] numbers)
    {
        foreach (int number in numbers)
        {
            yield return number;
        }
    }
}
