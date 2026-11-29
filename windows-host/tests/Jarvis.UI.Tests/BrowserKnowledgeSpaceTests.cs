using FluentAssertions;
using Jarvis.Browser.Core;
using Xunit;

namespace Jarvis.UI.Tests;

public sealed class BrowserKnowledgeSpaceTests
{
    [Fact]
    public void Create_Builds_A_Bounded_Collection_From_Explicit_Visible_Link_Selections()
    {
        var disclosure = Disclosure(Link("Arrays", "https://www.geeksforgeeks.org/array-data-structure/"), Link("Trees", "https://www.geeksforgeeks.org/binary-tree-data-structure/"));
        var clock = new FixedKnowledgeSpaceClock(new DateTimeOffset(2026, 11, 29, 10, 30, 0, TimeSpan.Zero));

        var collection = BrowserKnowledgeSpace.Create("GFG data structures", disclosure, disclosure.Links.Select(link => link.Id).ToArray(), clock);

        collection.Name.Should().Be("GFG data structures");
        collection.CreatedAt.Should().Be(clock.UtcNow);
        collection.MaxPages.Should().Be(BrowserKnowledgeSpace.DefaultMaximumPages);
        collection.MaxLinkDepth.Should().Be(BrowserKnowledgeSpace.DefaultMaximumLinkDepth);
        collection.Seeds.Should().HaveCount(2);
        collection.Seeds.Select(seed => seed.Label).Should().Contain(["Arrays", "Trees"]);
        collection.Seeds.Select(seed => seed.TargetFingerprint).Should().OnlyContain(value => value.Length == 64);
    }

    [Fact]
    public void Create_Rejects_Unknown_Duplicate_And_OverBudget_Selections()
    {
        var disclosure = Disclosure(Link("Arrays", "https://example.test/arrays"));
        var clock = new FixedKnowledgeSpaceClock(DateTimeOffset.UtcNow);

        var unknown = () => BrowserKnowledgeSpace.Create("DSA", disclosure, ["l-missing"], clock);
        var duplicate = () => BrowserKnowledgeSpace.Create("DSA", disclosure, [disclosure.Links[0].Id, disclosure.Links[0].Id], clock);
        var overBudget = () => BrowserKnowledgeSpace.Create(
            "DSA", disclosure, [disclosure.Links[0].Id], clock, maximumPages: 0);

        unknown.Should().Throw<ArgumentException>().WithMessage("*not part of the current page disclosure*");
        duplicate.Should().Throw<ArgumentException>().WithMessage("*more than once*");
        overBudget.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void AddDocument_Retains_Filtered_Content_Only_Once_Per_Selected_Seed()
    {
        var disclosure = Disclosure(Link("Arrays", "https://example.test/arrays"));
        var clock = new FixedKnowledgeSpaceClock(new DateTimeOffset(2026, 11, 29, 12, 0, 0, TimeSpan.Zero));
        var collection = BrowserKnowledgeSpace.Create("DSA", disclosure, [disclosure.Links[0].Id], clock);

        collection.AddDocument(collection.Seeds[0], disclosure with { Title = "Arrays", VisibleText = "Array content" }, clock);

        collection.Documents.Should().ContainSingle().Which.Should().BeEquivalentTo(
            new BrowserKnowledgeSpaceDocument("Arrays", collection.Seeds[0].TargetFingerprint, "Arrays", "Array content", clock.UtcNow));
        var duplicate = () => collection.AddDocument(collection.Seeds[0], disclosure, clock);
        duplicate.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Search_Returns_Local_Excerpt_With_Its_Source_Label()
    {
        var disclosure = Disclosure(Link("Arrays", "https://example.test/arrays"));
        var clock = new FixedKnowledgeSpaceClock(DateTimeOffset.UtcNow);
        var collection = BrowserKnowledgeSpace.Create("DSA", disclosure, [disclosure.Links[0].Id], clock);
        collection.AddDocument(collection.Seeds[0], disclosure with { VisibleText = "An array stores items in contiguous memory." }, clock);

        var results = collection.Search("How does array memory work?");

        results.Should().ContainSingle();
        results[0].SourceLabel.Should().Be("Arrays");
        results[0].Excerpt.Should().Contain("contiguous memory");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("line\nbreak")]
    public void Create_Rejects_Unsafe_Knowledge_Space_Names(string name)
    {
        var disclosure = Disclosure(Link("Arrays", "https://example.test/arrays"));

        var action = () => BrowserKnowledgeSpace.Create(name, disclosure, [disclosure.Links[0].Id], new FixedKnowledgeSpaceClock(DateTimeOffset.UtcNow));

        action.Should().Throw<ArgumentException>();
    }

    private static BrowserPageDisclosure Disclosure(params BrowserDisclosureLink[] links) => new(
        Guid.NewGuid(),
        BrowserTabId.New(),
        "main",
        "document",
        1,
        "Example",
        "Visible text",
        links,
        []);

    private static BrowserDisclosureLink Link(string label, string target) => new(
        $"l{Guid.NewGuid():N}"[..13], label, new Uri(target), "e1", "main", "document", 1, "fingerprint");

    private sealed class FixedKnowledgeSpaceClock(DateTimeOffset utcNow) : IKnowledgeSpaceClock
    {
        public DateTimeOffset UtcNow { get; } = utcNow;
    }
}
