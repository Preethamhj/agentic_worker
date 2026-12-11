using System.Text.Json;
using System.Text.Json.Nodes;
using System.Runtime.InteropServices;
using FluentAssertions;
using Jarvis.Safety;
using Xunit;

namespace Jarvis.Safety.Tests;

public class ToolPolicyTests
{
    private static readonly string ConfigDir = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "..", "config"));
    private readonly ToolPolicy _toolPolicy;

    public ToolPolicyTests()
    {
        var toolsRegistryPath = Path.Combine(ConfigDir, "tools.registry.json");
        var appsAllowlistPath = Path.Combine(ConfigDir, "apps.allowlist.json");
        _toolPolicy = ToolPolicy.FromFile(toolsRegistryPath, appsAllowlistPath);
    }

    [Fact]
    public void ScheduleReminder_Missing_Title_Is_Canonicalized_From_Message()
    {
        var args = new JsonObject
        {
            ["time_iso"] = "2026-10-21T10:00:00Z",
            ["message"] = "Review quarterly report"
        };

        var result = _toolPolicy.ValidateToolCall("task.schedule_reminder", args);

        result.IsValid.Should().BeTrue();
        args["task_name"]!.GetValue<string>().Should().Be("Review quarterly report");
    }

    [Fact]
    public void Reminder_Title_Truncation_Preserves_Text_Element_Boundaries()
    {
        var message = new string('a', 62) + "😀" + "tail";
        var title = ToolPolicy.TruncateReminderTitle(message);

        title.Should().Be(new string('a', 62));
        ToolPolicy.CountUtf16CodeUnits(title).Should().BeLessOrEqualTo(ToolPolicy.MaxReminderTaskNameLength);
    }

    [Fact]
    public void Enabled_Tool_With_Valid_Args_Succeeds()
    {
        var args = new JsonObject
        {
            ["path"] = @"C:\Users\test\Documents\Jarvis\test.txt",
            ["content"] = "hello world"
        };

        var result = _toolPolicy.ValidateToolCall("fs.create_file", args);
        result.IsValid.Should().BeTrue();
        result.PolicyRisk.Should().Be("medium");
    }

    [Fact]
    public void Disabled_Tool_Is_Rejected()
    {
        var args = new JsonObject
        {
            ["script"] = "Get-Process"
        };

        var result = _toolPolicy.ValidateToolCall("shell.run_powershell", args);
        result.IsValid.Should().BeFalse();
        result.ErrorMessage.Should().Contain("disabled");
    }

    [Fact]
    public void Unknown_Tool_Is_Rejected()
    {
        var args = new JsonObject();
        var result = _toolPolicy.ValidateToolCall("malicious.format_drive", args);

        result.IsValid.Should().BeFalse();
        result.ErrorMessage.Should().Contain("not registered");
    }

    [Fact]
    public void Missing_Required_Arg_Is_Rejected()
    {
        var args = new JsonObject
        {
            ["path"] = @"C:\Users\test\Documents\Jarvis\folder"
            // Missing "content" required by fs.create_file
        };

        var result = _toolPolicy.ValidateToolCall("fs.create_file", args);
        result.IsValid.Should().BeFalse();
        result.ErrorMessage.Should().Contain("schema");
    }

    [Fact]
    public void Unexpected_Extra_Arg_Is_Rejected()
    {
        var args = new JsonObject
        {
            ["path"] = @"C:\Users\test\Documents\Jarvis\folder",
            ["extra_arg"] = "disallowed"
        };

        var result = _toolPolicy.ValidateToolCall("fs.create_folder", args);
        result.IsValid.Should().BeFalse();
        result.ErrorMessage.Should().Contain("schema");
    }

    [Fact]
    public void Wrong_Arg_Type_Is_Rejected()
    {
        var args = new JsonObject
        {
            ["path"] = 12345 // should be string
        };

        var result = _toolPolicy.ValidateToolCall("fs.create_folder", args);
        result.IsValid.Should().BeFalse();
        result.ErrorMessage.Should().Contain("schema");
    }

    [Theory]
    [InlineData("notepad")]
    [InlineData("calc")]
    [InlineData("mspaint")]
    public void Allowlisted_App_Is_Accepted(string appId)
    {
        var args = new JsonObject
        {
            ["app_id"] = appId
        };

        var result = _toolPolicy.ValidateToolCall("app.launch", args);
        result.IsValid.Should().BeTrue();
        result.PolicyRisk.Should().Be("medium");
    }

    [Theory]
    [InlineData("cmd")]
    [InlineData("powershell")]
    [InlineData("malicious.exe")]
    [InlineData("unknown_app")]
    public void Non_Allowlisted_App_Is_Rejected(string appId)
    {
        var args = new JsonObject
        {
            ["app_id"] = appId
        };

        var result = _toolPolicy.ValidateToolCall("app.launch", args);
        result.IsValid.Should().BeFalse();
        result.ErrorMessage.Should().Contain("allowlist");
    }

    [Fact]
    public void Packaged_Notepad_Resolution_Prefers_Process_Architecture_Then_Highest_Version()
    {
        using var fixture = new PackagedNotepadFixture();
        var architecture = ArchitectureName(RuntimeInformation.ProcessArchitecture);
        var otherArchitecture = architecture == "x64" ? "arm64" : "x64";
        fixture.AddPackage("11.1.0.0", architecture);
        fixture.AddPackage("12.0.0.0", architecture);
        fixture.AddPackage("99.0.0.0", otherArchitecture);
        var policy = fixture.CreatePolicy("notepad", "notepad.exe");

        policy.TryResolveAllowedExecutablePath("notepad", out var path).Should().BeTrue();
        path.Should().Be(fixture.ExecutablePath("12.0.0.0", architecture));
    }

    [Fact]
    public void Packaged_Notepad_Resolution_Ignores_Other_Packages_And_Lookalike_Files()
    {
        using var fixture = new PackagedNotepadFixture();
        fixture.AddPackage("99.0.0.0", "x64", "Microsoft.WindowsNotepad.Evil_99.0.0.0_x64__publisher");
        fixture.AddFile(Path.Combine(fixture.Root, "Other", "Notepad.exe"));
        var policy = fixture.CreatePolicy("notepad", "notepad.exe");

        policy.TryResolveAllowedExecutablePath("notepad", out var path).Should().BeTrue();
        path.Should().Be(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "notepad.exe"));
    }

    [Fact]
    public void Registered_Notepad_Package_Root_Outside_WindowsApps_Is_Rejected()
    {
        using var fixture = new PackagedNotepadFixture();
        var packageName = "Microsoft.WindowsNotepad_11.0.0.0_x64__8wekyb3d8bbwe";
        var outsideRoot = Path.Combine(Path.GetTempPath(), $"jarvis-notepad-outside-{Guid.NewGuid():N}");
        try
        {
            ToolPolicy.IsRegisteredNotepadPackageRootAllowed(fixture.Root, packageName, outsideRoot)
                .Should().BeFalse();
        }
        finally
        {
            if (Directory.Exists(outsideRoot))
                Directory.Delete(outsideRoot, recursive: true);
        }
    }

    [Fact]
    public void Packaged_Notepad_Resolution_Rejects_A_Forged_Publisher_Id()
    {
        using var fixture = new PackagedNotepadFixture();
        fixture.AddPackage("11.0.0.0", "x64", "Microsoft.WindowsNotepad_11.0.0.0_x64__untrusted");
        var policy = fixture.CreatePolicy("notepad", "notepad.exe");

        policy.TryResolveAllowedExecutablePath("notepad", out var path).Should().BeTrue();
        path.Should().Be(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "notepad.exe"));
    }

    [Fact]
    public void Packaged_Notepad_Resolution_Rejects_A_Package_Reparse_Point()
    {
        using var fixture = new PackagedNotepadFixture();
        var packageName = "Microsoft.WindowsNotepad_11.0.0.0_x64__8wekyb3d8bbwe";
        var outsidePackage = Path.Combine(Path.GetTempPath(), $"jarvis-notepad-package-{Guid.NewGuid():N}");
        try
        {
            fixture.AddFile(Path.Combine(outsidePackage, "Notepad", "Notepad.exe"));
            Directory.CreateSymbolicLink(Path.Combine(fixture.Root, packageName), outsidePackage);
            var policy = fixture.CreatePolicy("notepad", "notepad.exe");

            policy.TryResolveAllowedExecutablePath("notepad", out var path).Should().BeTrue();
            path.Should().Be(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "notepad.exe"));
        }
        finally
        {
            if (Directory.Exists(Path.Combine(fixture.Root, packageName)))
                Directory.Delete(Path.Combine(fixture.Root, packageName));
            if (Directory.Exists(outsidePackage))
                Directory.Delete(outsidePackage, recursive: true);
        }
    }

    [Fact]
    public void Packaged_Notepad_Resolution_Does_Not_Apply_To_Other_App_Id()
    {
        using var fixture = new PackagedNotepadFixture();
        fixture.AddPackage("11.0.0.0", ArchitectureName(RuntimeInformation.ProcessArchitecture));
        var policy = fixture.CreatePolicy("other", "notepad.exe");

        policy.TryResolveAllowedExecutablePath("other", out var path).Should().BeTrue();
        Path.GetFullPath(path!).StartsWith(fixture.Root, StringComparison.OrdinalIgnoreCase).Should().BeFalse();
    }

    [Fact]
    public void Packaged_Notepad_Resolution_Falls_Back_To_System32_When_Package_Is_Absent()
    {
        using var fixture = new PackagedNotepadFixture();
        var policy = fixture.CreatePolicy("notepad", "notepad.exe");

        policy.TryResolveAllowedExecutablePath("notepad", out var path).Should().BeTrue();
        path.Should().Be(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "notepad.exe"));
    }

    [Theory]
    [InlineData("line one\nline two")]
    [InlineData("line one\rline two")]
    [InlineData("column\tvalue")]
    [InlineData("null\0byte")]
    public void Reminder_Message_With_Control_Characters_Is_Rejected(string message)
    {
        var args = ReminderArgs(message);

        var result = _toolPolicy.ValidateToolCall("task.schedule_reminder", args);

        result.IsValid.Should().BeFalse();
        result.ErrorMessage.Should().Contain("schema");
    }

    [Fact]
    public void Reminder_Message_Over_200_Characters_Is_Rejected()
    {
        var result = _toolPolicy.ValidateToolCall(
            "task.schedule_reminder",
            ReminderArgs(new string('x', ToolPolicy.MaxReminderMessageLength + 1)));

        result.IsValid.Should().BeFalse();
        result.ErrorMessage.Should().Contain("schema");
    }

    [Fact]
    public void Reminder_Message_Accepts_Punctuation_And_Kannada_Within_Limit()
    {
        var message = "Quote \" & 100% ಕನ್ನಡ ನಮಸ್ಕಾರ";

        var result = _toolPolicy.ValidateToolCall("task.schedule_reminder", ReminderArgs(message));

        result.IsValid.Should().BeTrue();
        ToolPolicy.IsValidReminderMessage(message).Should().BeTrue();
    }

    [Theory]
    [InlineData("0123456789abcdef0123456789abcdef", true)]
    [InlineData("0123456789abcdef0123456789abcde", false)]
    [InlineData("0123456789abcdef0123456789abcdef0", false)]
    [InlineData("0123456789abcdef0123456789abcdeg", false)]
    public void Reminder_Task_Id_Requires_Exactly_32_Hex_Characters(string taskId, bool expected)
    {
        ToolPolicy.IsValidReminderTaskId(taskId).Should().Be(expected);
    }

    [Theory]
    [InlineData("fs.search_files", "low")]
    [InlineData("fs.create_folder", "medium")]
    [InlineData("fs.create_file", "medium")]
    [InlineData("app.launch", "medium")]
    [InlineData("task.schedule_reminder", "medium")]
    [InlineData("setup.install_archive", "high")]
    [InlineData("setup.add_user_path", "high")]
    [InlineData("setup.verify_install", "medium")]
    [InlineData("shell.run_powershell", "high")]
    public void GetPolicyRisk_Returns_Correct_Registered_Risk(string toolId, string expectedRisk)
    {
        var risk = _toolPolicy.GetPolicyRisk(toolId);
        risk.Should().Be(expectedRisk);
    }

    private static JsonObject ReminderArgs(string message) =>
        new()
        {
            ["task_name"] = "Review",
            ["time_iso"] = "2026-10-16T09:00:00Z",
            ["message"] = message
        };

    private static string ArchitectureName(Architecture architecture) => architecture switch
    {
        Architecture.X64 => "x64",
        Architecture.X86 => "x86",
        Architecture.Arm64 => "arm64",
        Architecture.Arm => "arm",
        _ => architecture.ToString().ToLowerInvariant()
    };

    private sealed class PackagedNotepadFixture : IDisposable
    {
        public string Root { get; } = Path.Combine(Path.GetTempPath(), $"jarvis-notepad-{Guid.NewGuid():N}");

        public PackagedNotepadFixture() => Directory.CreateDirectory(Root);

        public void AddPackage(
            string version,
            string architecture,
            string packageName = null!)
        {
            packageName ??= $"Microsoft.WindowsNotepad_{version}_{architecture}__8wekyb3d8bbwe";
            AddFile(Path.Combine(Root, packageName, "Notepad", "Notepad.exe"));
        }

        public string ExecutablePath(string version, string architecture) =>
            Path.Combine(Root, $"Microsoft.WindowsNotepad_{version}_{architecture}__8wekyb3d8bbwe", "Notepad", "Notepad.exe");

        public void AddFile(string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, "test executable placeholder");
        }

        public ToolPolicy CreatePolicy(string appId, string executable) =>
            new(
                [],
                [new AllowedAppDefinition { AppId = appId, Executable = executable, DisplayName = appId }],
                Root);

        public void Dispose() => Directory.Delete(Root, recursive: true);
    }
}
