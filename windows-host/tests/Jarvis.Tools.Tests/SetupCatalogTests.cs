using System.Text.Json;
using FluentAssertions;
using Jarvis.Tools;
using Xunit;

namespace Jarvis.Tools.Tests;

public sealed class SetupCatalogTests
{
    [Fact]
    public void Checked_in_catalog_contains_python_and_flutter()
    {
        var repoRoot = Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory,
            "..", "..", "..", "..", "..", ".."));
        var catalog = SetupPackageCatalog.FromFile(
            Path.Combine(repoRoot, "config", "packages.catalog.json"));

        catalog.TryResolve("python311", out var python).Should().BeTrue();
        python!.ArchiveSha256.Should().Be("009d6bf7e3b2ddca3d784fa09f90fe54336d5b60f0e0f305c37f400bf83cfd3b");
        python.InstallLaunchers.Should().Equal("python.exe");
        python.ArchiveRoot.Should().Be(".");
        python.AddsUserPath.Should().BeFalse();
        python.ExecutionEnabled.Should().BeFalse();

        catalog.TryResolve("flutter", out var flutter).Should().BeTrue();
        flutter!.ArchiveSha256.Should().Be("83e0f5179acbef95a2f01db609753820296834fb7b4e15907a425726fb9963b3");
        flutter.InstallLaunchers.Should().Equal("bin/flutter.bat", "bin/dart.bat");
        flutter.AddsUserPath.Should().BeTrue();
        flutter.ExecutionEnabled.Should().BeTrue();
    }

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
                "source_type": "network",
                "archive_url": "https://downloads.example.com/example-1.0.0.zip",
                "archive_sha256": "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa",
                "archive_root": "example",
                "host": "downloads.example.com",
                "path_prefix": "/",
                "install_launchers": ["bin/example.bat"],
                "adds_user_path": true,
                "execution_enabled": true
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

    [Fact]
    public void Catalog_accepts_reviewed_offline_archive()
    {
        var catalog = SetupPackageCatalog.FromJson(
            """
            {
              "schema_version": 1,
              "packages": [{
                "package_id": "offline_example",
                "display_name": "Offline Example",
                "version": "1.0.0",
                "source_type": "offline",
                "archive_sha256": "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa",
                "archive_root": "example",
                "install_launchers": ["bin/example.exe"],
                "adds_user_path": false,
                "execution_enabled": true
              }]
            }
            """);

        catalog.TryResolve("offline_example", out var package).Should().BeTrue();
        package!.SourceType.Should().Be("offline");
        package.ArchiveUri.Should().BeNull();
        package.ArchiveSha256.Should().Be("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa");
    }
}
