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

/// <summary>A local retrieval result with a source label suitable for a user-visible citation.</summary>
public sealed record BrowserKnowledgeSpaceSearchResult(string SourceLabel, string Excerpt, int Score);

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

    /// <summary>Finds locally captured excerpts without sending collection content to a model.</summary>
    public IReadOnlyList<BrowserKnowledgeSpaceSearchResult> Search(string question, int maximumResults = 4)
    {
        if (string.IsNullOrWhiteSpace(question))
            throw new ArgumentException("A question is required.", nameof(question));
        if (maximumResults is < 1 or > 10)
            throw new ArgumentOutOfRangeException(nameof(maximumResults));
        var terms = Regex.Matches(question.ToLowerInvariant(), @"[\p{L}\p{N}]{3,}")
            .Select(match => match.Value).Distinct(StringComparer.Ordinal).ToArray();
        if (terms.Length == 0)
            return [];

        return _documents.Select(document =>
            new { Document = document, Score = terms.Sum(term => Regex.Matches(document.VisibleText, Regex.Escape(term), RegexOptions.IgnoreCase).Count) })
            .Where(item => item.Score > 0)
            .OrderByDescending(item => item.Score)
            .ThenBy(item => item.Document.SourceLabel, StringComparer.Ordinal)
            .Take(maximumResults)
            .Select(item => new BrowserKnowledgeSpaceSearchResult(item.Document.SourceLabel, Excerpt(item.Document.VisibleText, terms), item.Score))
            .ToArray();
    }

    private static string Excerpt(string text, IReadOnlyList<string> terms)
    {
        var match = terms.Select(term => text.IndexOf(term, StringComparison.OrdinalIgnoreCase)).FirstOrDefault(index => index >= 0);
        var start = Math.Max(0, match - 180);
        var length = Math.Min(700, text.Length - start);
        return text.Substring(start, length).Trim();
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
