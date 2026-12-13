using FluentAssertions;
using Jarvis.Contracts;
using Jarvis.Safety;
using Jarvis.Tools;
using Xunit;

namespace Jarvis.Tools.Tests;

public sealed class BuildAgentTests
{
    [Fact]
    public void StaticProjectRejectsUnsafeRelativePath()
    {
        StaticBuildCatalog.IsSafeRelativePath(@"..\index.html").Should().BeFalse();
        StaticBuildCatalog.IsSafeRelativePath(@"styles/css/site.css").Should().BeTrue();
    }

    [Fact]
    public void BuildProjectIdAcceptsJarvisSite()
    {
        StaticBuildCatalog.IsSafeProjectId("jarvis-site").Should().BeTrue();
        StaticBuildCatalog.IsSafeProjectId("-jarvis").Should().BeFalse();
        StaticBuildCatalog.IsSafeProjectId("jarvis-").Should().BeFalse();
    }

}
