using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.FileProviders;

namespace AlmightyShogun.AspNet.MaintenanceMode.Tests;

public sealed class TestWebHostEnvironment(string contentRootPath) : IWebHostEnvironment
{
    public string EnvironmentName { get; set; } = "Testing";

    public string WebRootPath { get; set; } = contentRootPath;

    public string ContentRootPath { get; set; } = contentRootPath;

    public string ApplicationName { get; set; } = "MaintenanceTests";

    public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();

    public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
}
