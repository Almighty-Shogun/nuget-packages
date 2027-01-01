namespace AlmightyShogun.AspNet.MaintenanceMode.Tests;

public sealed class TestDirectory : IDisposable
{
    public string StateFilePath => System.IO.Path.Combine(Path, "maintenance.json");

    public string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"maintenance-tests-{Guid.NewGuid():N}");

    public TestDirectory()
    {
        Directory.CreateDirectory(Path);
    }

    public string[] TempFiles() => Directory.GetFiles(Path, "*.tmp");

    public void Dispose()
    {
        if (Directory.Exists(Path))
        {
            Directory.Delete(Path, true);
        }
    }
}
