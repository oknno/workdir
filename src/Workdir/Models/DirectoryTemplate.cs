using System.Text.Json.Serialization;

namespace Workdir.Models;

[JsonConverter(typeof(JsonStringEnumConverter<TemporalCreationMode>))]
public enum TemporalCreationMode { MONTHLY, DAILY_ON_DEMAND, DAILY_FULL_MONTH }

public sealed record DirectoryTemplate(string Name, string Destination, string[] Subdirectories, bool Monthly = true,
    string? TemporalPattern = null, string DailyDirectory = "", string MonthCulture = "pt-BR",
    TemporalCreationMode? CreationMode = null);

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

public sealed record DirectoryPreviewEntry(string RelativePath, bool Exists);

public sealed record DirectoryPlan(string Workspace, string[] RelativeDirectories, string? TargetDirectory = null,
    DirectoryPreviewEntry[]? Entries = null);

public sealed record DirectoryCreationResult(string[] Created, string[] Preserved, string? FailedPath = null, string? Error = null)
{
    public bool Succeeded => Error is null;
    public string Feedback => !Succeeded
        ? $"[ERROR] Falha na criação.\n{Created.Length} criados / {Preserved.Length} preservados.\n"
            + (Created.Length == 0 ? "" : "Criados:\n" + string.Join("\n", Created) + "\n")
            + $"Falha em {FailedPath ?? "validação do plano"}: {Error}"
        : Created.Length == 0 ? "[OK] Estrutura já existente. Nenhuma alteração necessária."
        : Preserved.Length == 0 ? $"[OK] {Created.Length} diretórios criados."
        : $"[OK] {Created.Length} criados / {Preserved.Length} preservados.";
}

public sealed record CopyPlan(string Workspace, string Source, string DestinationDirectory, string FileName, bool AllowOnline = false)
{
    public string FinalPath => System.IO.Path.Combine(Workspace, DestinationDirectory, FileName);
}

public sealed record CopyResult(string Destination, long Bytes, string Sha256);
