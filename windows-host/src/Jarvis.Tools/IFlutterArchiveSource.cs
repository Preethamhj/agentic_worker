namespace Jarvis.Tools;

/// <summary>Downloads a Flutter release archive from the fixed official stable endpoint.</summary>
public interface IFlutterArchiveSource
{
    Task DownloadAsync(Uri archiveUri, string destinationPath, CancellationToken cancellationToken);
}
