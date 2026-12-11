using System.Text.Json;
using FluentAssertions;
using Jarvis.Tools;
using Xunit;

namespace Jarvis.Tools.Tests;

public sealed class SetupCatalogTests
{
    [Fact]
    public void Catalog_resolves_only_fixed_allowlisted_package()
    {
        var catalog = SetupPackageCatalog.FromJson(
            """
            {
              "schema_version": 1,
              "packages": [{
                "package_id": "example",
                "display_name": "Example",
                "version": "1.0.0",
                "archive_url": "https://downloads.example.com/example-1.0.0.zip",
                "archive_sha256": "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa",
                "archive_root": "example",
                "host": "downloads.example.com",
                "path_prefix": "/",
                "install_launchers": ["bin/example.bat"],
                "adds_user_path": true
              }]
            }
            """);

        var resolved = catalog.TryResolve("example", out var package);

        resolved.Should().BeTrue();
        package!.PackageId.Should().Be("example");
        package.InstallLaunchers.Should().Equal("bin/example.bat");
    }

    [Fact]
    public void Catalog_rejects_unapproved_package()
    {
        var catalog = SetupPackageCatalog.FromJson(
            """{"schema_version":1,"packages":[]}""");

        catalog.TryResolve("unknown", out var package).Should().BeFalse();
        package.Should().BeNull();
    }

    [Theory]
    [InlineData("C:\\Windows\\example")]
    [InlineData("C:\\Users\\public\\example")]
    [InlineData("..\\example")]
    public void Fixed_install_destination_rejects_outside_roots(string destination)
    {
        SetupPackageCatalog.IsWithinJarvisToolsRoot(
            destination,
            @"C:\Users\test\AppData\Local\Jarvis\Tools")
            .Should().BeFalse();
    }
}
