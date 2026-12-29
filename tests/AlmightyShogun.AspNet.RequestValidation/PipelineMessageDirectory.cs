namespace AlmightyShogun.AspNet.RequestValidation.Tests;

// A content root with messages/{language}/*.json files, deleted when the test ends.
public sealed class PipelineMessageDirectory : IDisposable
{
    public string Root { get; } = Directory.CreateTempSubdirectory("almightyshogun-request-validation-").FullName;

    public void Write(string language, string fileName, string content)
    {
        string directory = Path.Combine(Root, "messages", language);

        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, fileName), content);
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(Root, true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // A file that is still being closed can hold the directory for a moment; it is then left in the temp folder.
        }
    }
}
