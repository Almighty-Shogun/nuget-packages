namespace AlmightyShogun.AspNet.MaintenanceMode.Tests;

// Makes a file unreadable for this process: Windows by a handle that shares nothing, other systems by file mode 000.
public sealed class UnreadableFile : IDisposable
{
    private readonly string _path;

    private readonly FileStream? _lock;

    public UnreadableFile(string path)
    {
        _path = path;

        if (OperatingSystem.IsWindows())
        {
            _lock = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None);

            return;
        }

        Assert.SkipWhen(Environment.IsPrivilegedProcess, "The process runs as root, which reads a file whatever its mode.");

        File.SetUnixFileMode(path, UnixFileMode.None);
    }

    public void Dispose()
    {
        if (OperatingSystem.IsWindows())
        {
            _lock?.Dispose();

            return;
        }

        File.SetUnixFileMode(_path, UnixFileMode.UserRead | UnixFileMode.UserWrite);
    }
}
