using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Workdir.Services;

public enum ReparseKind { Local, Cloud, Junction, SymbolicLink, Unknown }

public sealed record PathMetadata(FileAttributes Attributes, uint Tag, ReparseKind Kind)
{
    public bool IsUnsafe => Kind is ReparseKind.Junction or ReparseKind.SymbolicLink or ReparseKind.Unknown;
    public bool IsOnlineOnly => (Attributes & (FileAttributes)(0x1000 | 0x40000 | 0x400000)) != 0;
}

public sealed class WorkspaceBoundary
{
    public static ReparseKind Classify(FileAttributes attributes, uint tag)
    {
        if ((attributes & FileAttributes.ReparsePoint) == 0) return ReparseKind.Local;
        if ((tag & 0xFFFF0FFF) == 0x9000001A) return ReparseKind.Cloud;
        return tag switch { 0xA0000003 => ReparseKind.Junction, 0xA000000C => ReparseKind.SymbolicLink, _ => ReparseKind.Unknown };
    }

    public static PathMetadata Inspect(string path)
    {
        // Attributes only, OPEN_REPARSE_POINT: do not follow links or request file content.
        using var handle = CreateFile(path, 0x80, 3, IntPtr.Zero, 3, 0x02300000, IntPtr.Zero);
        if (handle.IsInvalid || !GetFileInformationByHandleEx(handle, 9, out var info, 8))
            throw new IOException("Não foi possível consultar os metadados do caminho.", new Win32Exception(Marshal.GetLastWin32Error()));
        return new((FileAttributes)info.Attributes, info.Tag, Classify((FileAttributes)info.Attributes, info.Tag));
    }
    public string Root { get; }

    public WorkspaceBoundary(string root)
    {
        if (!Path.IsPathFullyQualified(root)) throw new IOException("Workspace deve ser um caminho absoluto.");
        Root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(root));
        if (!Directory.Exists(Root)) throw new DirectoryNotFoundException("Workspace indisponível.");
    }

    public static string ValidateRelative(string relative, bool allowRoot = true)
    {
        if (allowRoot && string.IsNullOrEmpty(relative)) return "";
        if (string.IsNullOrWhiteSpace(relative) || Path.IsPathRooted(relative) || relative.Contains(':'))
            throw new IOException("Informe um caminho relativo ao workspace.");
        var parts = relative.Replace('/', '\\').Split('\\');
        foreach (var part in parts) NamingService.ValidateComponent(part);
        return Path.Combine(parts);
    }

    public string Resolve(string relative)
    {
        var valid = ValidateRelative(relative);
        var full = Path.GetFullPath(Path.Combine(Root, valid));
        if (!full.Equals(Root, StringComparison.OrdinalIgnoreCase)
            && !full.StartsWith(Path.EndsInDirectorySeparator(Root) ? Root : Root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new IOException("Caminho fora do workspace.");
        return full;
    }

    public string Relative(string absolute)
    {
        if (!Path.IsPathFullyQualified(absolute)) throw new IOException("Diretório deve ser absoluto.");
        var relative = Path.GetRelativePath(Root, Path.GetFullPath(absolute));
        return relative == "." ? "" : ValidateRelative(relative);
    }

    public IDisposable Lock(string relative = "", bool allowMissing = false) =>
        LockAbsolute(Resolve(relative), allowMissing);

    // Open each ancestor without following reparse points and without FILE_SHARE_DELETE.
    // Holding these handles prevents junction insertion/ancestor renames during our operation.
    public static IDisposable LockAbsolute(string path, bool allowMissing = false)
    {
        var full = Path.GetFullPath(path);
        var volume = Path.GetPathRoot(full)!;
        var current = volume;
        var lease = new PathLease();
        try
        {
            var components = new[] { "" }.Concat(full[volume.Length..].Split('\\', StringSplitOptions.RemoveEmptyEntries));
            foreach (var component in components)
            {
                current = Path.Combine(current, component);
                // OPEN_REPARSE_POINT | BACKUP_SEMANTICS | OPEN_NO_RECALL: metadata validation never requests hydration.
                var handle = CreateFile(current, 0x81, 3, IntPtr.Zero, 3, 0x02300000, IntPtr.Zero);
                if (handle.IsInvalid)
                {
                    var error = Marshal.GetLastWin32Error();
                    handle.Dispose();
                    if (allowMissing && error is 2 or 3) break;
                    throw new IOException("Caminho indisponível ou sem permissão.", new Win32Exception(error));
                }
                lease.Handles.Add(handle);
                if (!GetFileInformationByHandleEx(handle, 9, out var info, 8))
                    throw new IOException("Não foi possível validar o caminho.", new Win32Exception(Marshal.GetLastWin32Error()));

                // Cloud reparse tags describe placeholders, not a redirection. Directory metadata is safe.
                var kind = Classify((FileAttributes)info.Attributes, info.Tag);
                if (kind is ReparseKind.Junction or ReparseKind.SymbolicLink or ReparseKind.Unknown)
                    throw new IOException("Links, junctions e pontos de redirecionamento são bloqueados.");
                if (!current.Equals(full, StringComparison.OrdinalIgnoreCase) && (info.Attributes & 0x10) == 0)
                    throw new IOException("Um arquivo ocupa o caminho de um diretório.");
            }
            return lease;
        }
        catch { lease.Dispose(); throw; }
    }

    public static void RequireLocalFile(string path, bool allowOnline = false)
    {
        var metadata = Inspect(path);
        if (metadata.IsUnsafe) throw new IOException("Link ou reparse point desconhecido bloqueado.");
        if ((metadata.Attributes & FileAttributes.Directory) != 0) throw new IOException("Selecione um arquivo.");
        if (metadata.IsOnlineOnly && !(allowOnline && metadata.Kind == ReparseKind.Cloud))
            throw new IOException("Arquivo somente online. Disponibilize-o localmente antes de copiar ou abrir.");
    }

    // Validate and read the same handle. NO_RECALL and OPEN_REPARSE_POINT avoid implicit hydration/redirection.
    public static FileStream OpenLocalRead(string path)
    {
        var handle = CreateFile(path, 0x80000000, 1, IntPtr.Zero, 3, 0x00300000, IntPtr.Zero);
        try
        {
            if (handle.IsInvalid || !GetFileInformationByHandleEx(handle, 9, out var info, 8))
                throw new IOException("Não foi possível abrir Markdown local.", new Win32Exception(Marshal.GetLastWin32Error()));
            var attributes = (FileAttributes)info.Attributes;
            var metadata = new PathMetadata(attributes, info.Tag, Classify(attributes, info.Tag));
            if (metadata.IsUnsafe || metadata.IsOnlineOnly || (attributes & FileAttributes.Directory) != 0)
                throw new IOException("Leitura de Markdown requer arquivo local, sem redirecionamentos.");
            return new FileStream(handle, FileAccess.Read);
        }
        catch { handle.Dispose(); throw; }
    }

    private sealed class PathLease : IDisposable
    {
        public List<SafeFileHandle> Handles { get; } = [];
        public void Dispose()
        {
            for (var i = Handles.Count - 1; i >= 0; i--) Handles[i].Dispose();
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct AttributeTag { public uint Attributes; public uint Tag; }

    [DllImport("kernel32.dll", EntryPoint = "CreateFileW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeFileHandle CreateFile(string name, uint access, uint share, IntPtr security,
        uint creation, uint flags, IntPtr template);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetFileInformationByHandleEx(SafeFileHandle handle, int infoClass,
        out AttributeTag information, uint size);
}
