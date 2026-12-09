using System.Net;

namespace Jarvis.Tools;

/// <summary>Downloads only official stable Windows Flutter SDK archives over HTTPS.</summary>
public sealed class OfficialFlutterArchiveSource : IFlutterArchiveSource
{
    private const long MaximumArchiveBytes = 4L * 1024 * 1024 * 1024;
    private static readonly HttpClient Client = new(new HttpClientHandler
    {
        AllowAutoRedirect = false,
        UseProxy = false
    })
    {
        Timeout = Timeout.InfiniteTimeSpan
    };

    private readonly IFlutterDownloadPolicy _downloadPolicy;

    public OfficialFlutterArchiveSource(IFlutterDownloadPolicy? downloadPolicy = null)
    {
        _downloadPolicy = downloadPolicy ?? new DenyFlutterDownloadPolicy();
    }

    public async Task DownloadAsync(
        Uri archiveUri,
        string destinationPath,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(archiveUri);
        ArgumentException.ThrowIfNullOrWhiteSpace(destinationPath);
        cancellationToken.ThrowIfCancellationRequested();
        ValidateUri(archiveUri);
        if (!_downloadPolicy.IsAllowed(archiveUri))
            throw new InvalidOperationException("Flutter archive downloads are disabled by the controlled network policy.");

        using var request = new HttpRequestMessage(HttpMethod.Get, archiveUri);
        using var response = await Client.SendAsync(
            request,
            HttpCompletionOption.ResponseHeadersRead,
            cancellationToken).ConfigureAwait(false);
        if (response.StatusCode != HttpStatusCode.OK)
        {
            throw new HttpRequestException($"Flutter archive server returned HTTP {(int)response.StatusCode}.");
        }
        if (response.Content.Headers.ContentLength is > MaximumArchiveBytes)
        {
            throw new InvalidDataException("Flutter archive exceeds the 4 GiB download limit.");
        }

        await using var source = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        await using var destination = new FileStream(
            destinationPath,
            FileMode.CreateNew,
            FileAccess.Write,
            FileShare.None,
            bufferSize: 1024 * 1024,
            useAsync: true);
        var buffer = new byte[1024 * 1024];
        long totalBytes = 0;
        while (true)
        {
            var read = await source.ReadAsync(buffer, cancellationToken).ConfigureAwait(false);
            if (read == 0)
                break;
            totalBytes = checked(totalBytes + read);
            if (totalBytes > MaximumArchiveBytes)
                throw new InvalidDataException("Flutter archive exceeds the 4 GiB download limit.");
            await destination.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
        }
        await destination.FlushAsync(cancellationToken).ConfigureAwait(false);
    }

    private static void ValidateUri(Uri archiveUri)
    {
        if (!archiveUri.IsAbsoluteUri
            || !string.Equals(archiveUri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)
            || !string.Equals(archiveUri.Host, "storage.googleapis.com", StringComparison.OrdinalIgnoreCase)
            || archiveUri.Port != 443
            || !string.IsNullOrEmpty(archiveUri.UserInfo)
            || !string.IsNullOrEmpty(archiveUri.Query)
            || !string.IsNullOrEmpty(archiveUri.Fragment)
            || !System.Text.RegularExpressions.Regex.IsMatch(
                archiveUri.AbsolutePath,
                @"\A/flutter_infra_release/releases/stable/windows/flutter_windows_\d+\.\d+\.\d+-stable\.zip\z",
                System.Text.RegularExpressions.RegexOptions.CultureInvariant))
        {
            throw new InvalidOperationException("Only the official Flutter stable Windows archive URL is permitted.");
        }
    }
}

internal sealed class DenyFlutterDownloadPolicy : IFlutterDownloadPolicy
{
    public bool IsAllowed(Uri archiveUri) => false;
}
