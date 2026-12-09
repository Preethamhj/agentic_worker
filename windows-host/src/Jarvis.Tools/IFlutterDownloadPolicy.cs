namespace Jarvis.Tools;

/// <summary>Authorizes exactly one externally downloaded Flutter archive.</summary>
public interface IFlutterDownloadPolicy
{
    bool IsAllowed(Uri archiveUri);
}
