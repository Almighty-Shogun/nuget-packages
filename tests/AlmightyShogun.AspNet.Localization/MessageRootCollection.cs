namespace AlmightyShogun.AspNet.Localization.Tests;

// The message provider also searches the shared output and working directories, so the tests that write there
// run alone.
[CollectionDefinition(nameof(MessageRootCollection), DisableParallelization = true)]
public sealed class MessageRootCollection;
