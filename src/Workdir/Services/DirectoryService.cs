using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using Workdir.Models;

namespace Workdir.Services;

public sealed class DirectoryCreationException(DirectoryCreationResult result, Exception cause)
    : IOException(result.Feedback, cause)
{
    public DirectoryCreationResult Result { get; } = result;
}

public sealed class DirectoryService
{
    // Compatibility entry point: the original explicit monthly/daily choice remains available.
    public DirectoryPlan Preview(string workspace, DirectoryTemplate template, DateTime date, bool daily) =>
        BuildPlan(workspace, template, date, daily ? TemporalCreationMode.DAILY_ON_DEMAND : TemporalCreationMode.MONTHLY);

    public DirectoryPlan Preview(string workspace, DirectoryTemplate template, DateTime date) =>
        BuildPlan(workspace, template, date, template.CreationMode
            ?? throw new InvalidDataException("Template legado: escolha mensal ou diário antes da prévia."));

    private static DirectoryPlan BuildPlan(string workspace, DirectoryTemplate template, DateTime date, TemporalCreationMode mode)
    {
        TemplateService.Validate(template);
        if (!Enum.IsDefined(mode)) throw new InvalidDataException("Modo de criação desconhecido.");
        var boundary = new WorkspaceBoundary(workspace);
        var daily = mode != TemporalCreationMode.MONTHLY;
        var dates = mode == TemporalCreationMode.DAILY_FULL_MONTH
            ? Enumerable.Range(1, DateTime.DaysInMonth(date.Year, date.Month)).Select(day => new DateTime(date.Year, date.Month, day))
            : new[] { date }.AsEnumerable();
        var destinations = dates.Select(day => TemporalPaths.Context(template, day, daily));
        var paths = destinations.SelectMany(destination => new[] { destination }.Concat(daily
                ? Enumerable.Empty<string>() : template.Subdirectories.Select(p => Path.Combine(destination, p))))
            .SelectMany(Ancestors).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        ValidateCount(paths);
        var entries = new List<DirectoryPreviewEntry>();
        foreach (var relative in paths)
        {
            ValidatePath(boundary, relative);
            entries.Add(new(relative, Directory.Exists(boundary.Resolve(relative))));
        }
        var target = TemporalPaths.Context(template, date, mode == TemporalCreationMode.DAILY_ON_DEMAND);
        return new(boundary.Root, paths, target, entries.ToArray());
    }

    public DirectoryCreationResult Create(DirectoryPlan plan)
    {
        var created = new List<string>();
        var preserved = new List<string>();
        string? current = null;
        try
        {
            var boundary = new WorkspaceBoundary(plan.Workspace);
            ValidateCount(plan.RelativeDirectories);
            var paths = plan.RelativeDirectories.SelectMany(Ancestors).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            ValidateCount(paths);
            // Reject known invalid/conflicting paths before starting writes.
            foreach (var relative in paths) { current = relative; ValidatePath(boundary, relative); }
            foreach (var relative in paths)
            {
                current = relative;
                var parentPath = Path.GetDirectoryName(relative) ?? "";
                using var parent = boundary.Lock(parentPath);
                using var candidate = boundary.Lock(relative, allowMissing: true);
                var full = boundary.Resolve(relative);
                // Native return value distinguishes our creation from an already-existing directory,
                // even when another process creates it after the preview. Never replace an entry.
                var createdNow = CreateDirectory(full, IntPtr.Zero);
                if (createdNow) created.Add(relative);
                else
                {
                    var error = Marshal.GetLastWin32Error();
                    if (error != 183 || !Directory.Exists(full))
                        throw new IOException("Não foi possível criar o diretório.", new Win32Exception(error));
                }
                using var verified = boundary.Lock(relative);
                if (!createdNow) preserved.Add(relative);
            }
            return new(created.ToArray(), preserved.ToArray());
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or System.Security.SecurityException)
        {
            var detail = ex.InnerException is Win32Exception win32 ? $"{ex.Message} {win32.Message}" : ex.Message;
            var result = new DirectoryCreationResult(created.ToArray(), preserved.ToArray(), current, detail);
            throw new DirectoryCreationException(result, ex);
        }
    }

    private static void ValidateCount(string[]? paths)
    {
        if (paths is null || paths.Length is 0 or > 2000) throw new IOException("Estrutura inválida ou acima de 2.000 diretórios.");
    }

    private static void ValidatePath(WorkspaceBoundary boundary, string relative)
    {
        WorkspaceBoundary.ValidateRelative(relative, allowRoot: false);
        using var lease = boundary.Lock(relative, allowMissing: true);
        if (File.Exists(boundary.Resolve(relative))) throw new IOException("Um arquivo ocupa o caminho de um diretório previsto.");
    }

    private static IEnumerable<string> Ancestors(string relative)
    {
        var current = "";
        foreach (var component in WorkspaceBoundary.ValidateRelative(relative, allowRoot: false).Split('\\'))
        {
            current = Path.Combine(current, component);
            yield return current;
        }
    }

    [DllImport("kernel32.dll", EntryPoint = "CreateDirectoryW", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CreateDirectory(string path, IntPtr securityAttributes);
}
