using System.Text.RegularExpressions;

namespace Jarvis.Browser.Core;

/// <summary>Provides UTC time when a knowledge space is created.</summary>
public interface IKnowledgeSpaceClock
{
    /// <summary>Gets the current UTC time.</summary>
    DateTimeOffset UtcNow { get; }
}

/// <summary>One explicit, locally retained seed selected from a visible browser link.</summary>
public sealed record BrowserKnowledgeSpaceSeed(
    string Label,
    Uri Target,
    string TargetFingerprint);

/// <summary>A credential-filtered page captured locally from an explicitly selected seed.</summary>
public sealed record BrowserKnowledgeSpaceDocument(
    string SourceLabel,
    string SourceFingerprint,
    string Title,
    string VisibleText,
    DateTimeOffset CapturedAt);

/// <summary>
/// A bounded, user-curated browser knowledge-space collection. It records only the
/// seed links approved for future ingestion; it does not fetch, crawl, disclose, or
/// send page content to a model.
/// </summary>
public sealed class BrowserKnowledgeSpace
{
    /// <summary>The default upper bound for future collection ingestion.</summary>
    public const int DefaultMaximumPages = 25;

    /// <summary>The default number of link hops allowed from selected seed pages.</summary>
    public const int DefaultMaximumLinkDepth = 1;

    private BrowserKnowledgeSpace(
        Guid id,
        string name,
        DateTimeOffset createdAt,
        int maximumPages,
        int maximumLinkDepth,
        IReadOnlyList<BrowserKnowledgeSpaceSeed> seeds)
    {
        Id = id;
        Name = name;
        CreatedAt = createdAt;
        MaxPages = maximumPages;
        MaxLinkDepth = maximumLinkDepth;
        Seeds = seeds;
        _documents = [];
    }

    /// <summary>Gets the local collection identifier.</summary>
    public Guid Id { get; }

    /// <summary>Gets the user-assigned collection name.</summary>
    public string Name { get; }

    /// <summary>Gets when the collection was created.</summary>
    public DateTimeOffset CreatedAt { get; }

    /// <summary>Gets the maximum number of pages a later ingestion phase may collect.</summary>
    public int MaxPages { get; }

    /// <summary>Gets the maximum depth a later ingestion phase may traverse.</summary>
    public int MaxLinkDepth { get; }

    /// <summary>Gets the exact visible links selected by the user.</summary>
    public IReadOnlyList<BrowserKnowledgeSpaceSeed> Seeds { get; }

    private readonly List<BrowserKnowledgeSpaceDocument> _documents;

    /// <summary>Gets the local, filtered documents captured for this collection.</summary>
    public IReadOnlyList<BrowserKnowledgeSpaceDocument> Documents => _documents.AsReadOnly();

    /// <summary>Adds one filtered document after the browser has navigated to the exact selected seed.</summary>
    public void AddDocument(
        BrowserKnowledgeSpaceSeed seed,
        BrowserPageDisclosure disclosure,
        IKnowledgeSpaceClock clock)
    {
        ArgumentNullException.ThrowIfNull(seed);
        ArgumentNullException.ThrowIfNull(disclosure);
        ArgumentNullException.ThrowIfNull(clock);
        if (!Seeds.Contains(seed))
            throw new ArgumentException("The document source is not a seed in this knowledge space.", nameof(seed));
        if (_documents.Any(document => document.SourceFingerprint == seed.TargetFingerprint))
            throw new InvalidOperationException("This selected page was already imported into the knowledge space.");

        _documents.Add(new BrowserKnowledgeSpaceDocument(
            seed.Label,
            seed.TargetFingerprint,
            disclosure.Title,
            disclosure.VisibleText,
            clock.UtcNow));
    }

    /// <summary>Creates a collection from unique, explicit temporary link identifiers.</summary>
    public static BrowserKnowledgeSpace Create(
        string name,
        BrowserPageDisclosure disclosure,
        IReadOnlyCollection<string> selectedLinkIds,
        IKnowledgeSpaceClock clock,
        int maximumPages = DefaultMaximumPages,
        int maximumLinkDepth = DefaultMaximumLinkDepth)
    {
        ArgumentNullException.ThrowIfNull(disclosure);
        ArgumentNullException.ThrowIfNull(selectedLinkIds);
        ArgumentNullException.ThrowIfNull(clock);
        var normalizedName = NormalizeName(name);
        ValidateLimits(maximumPages, maximumLinkDepth);
        if (selectedLinkIds.Count == 0)
            throw new ArgumentException("Select at least one visible link for a knowledge space.", nameof(selectedLinkIds));
        if (selectedLinkIds.Count > maximumPages)
            throw new ArgumentException("The selected links exceed the configured page budget.", nameof(selectedLinkIds));

        var uniqueIds = new HashSet<string>(StringComparer.Ordinal);
        var seeds = new List<BrowserKnowledgeSpaceSeed>(selectedLinkIds.Count);
        foreach (var linkId in selectedLinkIds)
        {
            if (string.IsNullOrWhiteSpace(linkId))
                throw new ArgumentException("A selected link identifier is required.", nameof(selectedLinkIds));
            if (!uniqueIds.Add(linkId))
                throw new ArgumentException("A visible link cannot be selected more than once.", nameof(selectedLinkIds));
            var link = disclosure.FindLink(linkId)
                ?? throw new ArgumentException("A selected link is not part of the current page disclosure.", nameof(selectedLinkIds));
            seeds.Add(new BrowserKnowledgeSpaceSeed(link.Label, link.Target, BrowserPageDisclosure.Fingerprint(link.Target)));
        }

        return new BrowserKnowledgeSpace(
            Guid.NewGuid(),
            normalizedName,
            clock.UtcNow,
            maximumPages,
            maximumLinkDepth,
            Array.AsReadOnly(seeds.ToArray()));
    }

    private static string NormalizeName(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new ArgumentException("A knowledge-space name is required.", nameof(value));
        if (value.Any(char.IsControl))
            throw new ArgumentException("A knowledge-space name cannot contain control characters.", nameof(value));
        var normalized = Regex.Replace(value, @"\s+", " ").Trim();
        if (normalized.Length > 80)
            throw new ArgumentException("A knowledge-space name can contain at most 80 characters.", nameof(value));
        return normalized;
    }

    private static void ValidateLimits(int maximumPages, int maximumLinkDepth)
    {
        if (maximumPages is < 1 or > 200)
            throw new ArgumentOutOfRangeException(nameof(maximumPages), "The page budget must be between 1 and 200.");
        if (maximumLinkDepth is < 0 or > 2)
            throw new ArgumentOutOfRangeException(nameof(maximumLinkDepth), "The link depth must be between 0 and 2.");
    }
}
