namespace Workdir.Models;

public sealed record DirectoryTemplate(string Name, string Destination, string[] Subdirectories, bool Monthly = true,
    string? TemporalPattern = null, string DailyDirectory = "", string MonthCulture = "pt-BR");

public sealed record OrganizationOptions(
    string NamingPattern = "{date}_{subject}_{description}",
    string? TemporaryDirectory = null,
    string? TemporaryWorkspace = null);

public sealed record WorkspaceEntry(string Name, string RelativePath, string Type, long? Size,
    DateTime Modified, bool IsDirectory, bool IsBlocked)
{
    public string DisplaySize => Size is not { } size ? "—" : size < 1024 ? $"{size} B"
        : size < 1024L * 1024 ? $"{size / 1024d:0.##} KB"
        : size < 1024L * 1024 * 1024 ? $"{size / (1024d * 1024):0.##} MB"
        : $"{size / (1024d * 1024 * 1024):0.##} GB";
}

public sealed record DirectoryPlan(string Workspace, string[] RelativeDirectories, string? TargetDirectory = null);

public sealed record CopyPlan(string Workspace, string Source, string DestinationDirectory, string FileName, bool AllowOnline = false)
{
    public string FinalPath => System.IO.Path.Combine(Workspace, DestinationDirectory, FileName);
}

public sealed record CopyResult(string Destination, long Bytes, string Sha256);
