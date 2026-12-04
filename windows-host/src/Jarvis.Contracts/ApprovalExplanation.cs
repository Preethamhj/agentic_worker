namespace Jarvis.Contracts;

/// <summary>Plain-language information about a registered operation, not a verification result.</summary>
public sealed record ApprovalExplanation(string Purpose, string Effect, string Verification)
{
    /// <summary>Describes known operations without relying on model-generated claims.</summary>
    public static ApprovalExplanation ForTool(string toolId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(toolId);
        const string purpose = "This step was proposed for your request. Deny it if it is unexpected.";
        var (effect, verification) = toolId switch
        {
            "fs.create_file" => (
                "Creates the specified file and may create missing parent folders. Existing files are not overwritten.",
                "The verifier checks the file's location, content hash, size and observed filesystem changes."),
            "fs.create_folder" => (
                "Creates the specified folder and any missing parent folders.",
                "The verifier checks the folder's location and observed filesystem changes."),
            "app.launch" => (
                "Starts the specified allowlisted application. The application may make further changes itself.",
                "The verifier checks the observed process identity, image and execution context."),
            "task.schedule_reminder" => (
                "Creates a one-time reminder payload and a Windows scheduled task.",
                "The verifier checks the scheduler's task registration and configured action and schedule."),
            "browser.open_link" => (
                "Opens the selected page link in a new tab in the browser, contacting the destination website.",
                "The verifier checks the browser's destination tab and address against the approved target."),
            "browser.search" => (
                "Enters the specified query into the current website and submits it to that website.",
                "The verifier checks the browser address for the approved search query."),
            "fs.search_files" => (
                "Searches for files within the allowed roots without intentionally changing them.",
                "The verifier independently observes the matching filesystem entries."),
            _ => (
                "The operation's effects are unknown; review the canonical arguments carefully.",
                "The verification method is unknown.")
        };
        return new ApprovalExplanation(purpose, effect, verification);
    }
}
