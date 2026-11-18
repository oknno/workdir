using System.IO;
using System.Security;
using System.Text.Json;
using Workdir.Models;

namespace Workdir.Services;

public sealed record SettingsResult(string? WorkspacePath, string Message, bool IsReady);

public sealed class SettingsService(string filePath)
{
    public static string DefaultFilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Workdir", "settings.json");

    public SettingsResult Load()
    {
        try
        {
            var settings = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(filePath));
            if (!IsAbsolutePath(settings?.WorkspacePath))
                return new(null, "Configuração inválida. Selecione um diretório existente.", false);

            return Directory.Exists(settings!.WorkspacePath)
                ? new(settings.WorkspacePath, "Workspace configurado.", true)
                : new(settings.WorkspacePath, "Workspace indisponível. Selecione um diretório existente.", false);
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return new(null, "Selecione um diretório de trabalho para começar.", false);
        }
        catch (Exception ex) when (IsExpectedFailure(ex))
        {
            return new(null, "Não foi possível ler a configuração. Selecione novamente o workspace.", false);
        }
    }

    public SettingsResult Save(string workspacePath)
    {
        if (!IsAbsolutePath(workspacePath) || !Directory.Exists(workspacePath))
            return new(null, "Diretório indisponível. A configuração anterior foi mantida.", false);

        string? temporaryPath = null;
        try
        {
            var directory = Path.GetDirectoryName(Path.GetFullPath(filePath))!;
            Directory.CreateDirectory(directory);
            temporaryPath = Path.Combine(directory, $"settings.{Guid.NewGuid():N}.tmp");
            var json = JsonSerializer.Serialize(new AppSettings(Path.GetFullPath(workspacePath)),
                new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(temporaryPath, json);
            File.Move(temporaryPath, filePath, overwrite: true);
            return new(Path.GetFullPath(workspacePath), "Workspace configurado e salvo.", true);
        }
        catch (Exception ex) when (IsExpectedFailure(ex))
        {
            return new(null, "Não foi possível salvar a configuração. A configuração anterior foi mantida.", false);
        }
        finally
        {
            if (temporaryPath is not null)
            {
                try { File.Delete(temporaryPath); }
                catch (Exception ex) when (IsExpectedFailure(ex)) { /* Cleanup of our own temporary file only. */ }
            }
        }
    }

    private static bool IsAbsolutePath(string? path) =>
        !string.IsNullOrWhiteSpace(path) && path.IndexOf('\0') < 0 && Path.IsPathFullyQualified(path);

    private static bool IsExpectedFailure(Exception ex) =>
        ex is IOException or UnauthorizedAccessException or JsonException or ArgumentException
            or NotSupportedException or SecurityException;
}
