using System.Diagnostics;
using System.IO;
using Workdir.Models;

namespace Workdir.Services;

public sealed class ExplorerService
{
    public WorkspaceEntry[] List(string workspace, string relative)
    {
        var boundary = new WorkspaceBoundary(workspace);
        using var lease = boundary.Lock(relative);
        var directory = new DirectoryInfo(boundary.Resolve(relative));
        // Top-level metadata only; no streams and no recursive search.
        return directory.EnumerateFileSystemInfos().Where(info => !info.Name.StartsWith("~$", StringComparison.Ordinal)).Select(info =>
        {
            var attributes = info.Attributes;
            var isDirectory = (attributes & FileAttributes.Directory) != 0;
            var metadata = WorkspaceBoundary.Inspect(info.FullName);
            var blocked = metadata.IsUnsafe;
            var type = metadata.Kind switch
            {
                ReparseKind.Cloud => metadata.IsOnlineOnly ? "nuvem · online" : "nuvem · local",
                ReparseKind.Junction => "junction bloqueada",
                ReparseKind.SymbolicLink => "link simbólico bloqueado",
                ReparseKind.Unknown => "reparse desconhecido",
                _ => isDirectory ? "diretório" : info.Extension.Length == 0 ? "arquivo" : info.Extension
            };
            return new WorkspaceEntry(info.Name, boundary.Relative(info.FullName),
                type,
                !isDirectory && !blocked ? ((FileInfo)info).Length : null,
                info.LastWriteTime, isDirectory, blocked);
        }).OrderByDescending(e => e.IsDirectory).ThenBy(e => e.Name, StringComparer.OrdinalIgnoreCase).ToArray();
    }

    public void Open(string workspace, string relative, bool allowOnline = false)
    {
        var boundary = new WorkspaceBoundary(workspace);
        using var lease = boundary.Lock(relative);
        var full = boundary.Resolve(relative);
        if (!Directory.Exists(full)) WorkspaceBoundary.RequireLocalFile(full, allowOnline);
        Process.Start(new ProcessStartInfo(full) { UseShellExecute = true });
    }
}
