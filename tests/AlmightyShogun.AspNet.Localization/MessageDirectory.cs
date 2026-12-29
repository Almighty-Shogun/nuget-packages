namespace AlmightyShogun.AspNet.Localization.Tests;

public sealed class MessageDirectory : IDisposable
{
    public string Root { get; } = Directory.CreateTempSubdirectory("almightyshogun-localization-").FullName;

    public string Write(string language, string fileName, string content)
    {
        string directory = Path.Combine(Root, "messages", language);

        Directory.CreateDirectory(directory);

        string filePath = Path.Combine(directory, fileName);

        File.WriteAllText(filePath, content);

        return filePath;
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(Root, true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // A watcher that is still closing can hold the directory for a moment; the directory is then left in the temp folder.
        }
    }
}
