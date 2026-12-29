using Microsoft.Extensions.Hosting;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.FileProviders;

namespace AlmightyShogun.AspNet.Localization.Tests;

public sealed class TestWebHostEnvironment : IWebHostEnvironment
{
    public string WebRootPath { get; set; } = "";

    public string ContentRootPath { get; set; } = "";

    public string ApplicationName { get; set; } = "Tests";

    public string EnvironmentName { get; set; } = Environments.Development;

    public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();

    public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
}
