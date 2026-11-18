using System.IO;
using System.Security.Cryptography;
using System.Text;
using Workdir.Models;

namespace Workdir.Services;

public sealed record JournalSnapshot(string Workspace, string Directory, string Content, string? Revision);
public sealed class JournalConflictException(string message) : IOException(message);

public sealed class JournalService
{
    public const int MaxBytes = 2 * 1024 * 1024;
    public static string DayDirectory(DirectoryTemplate template, DateTime date)
    {
        TemplateService.Validate(template);
        if (template.CreationMode == TemporalCreationMode.MONTHLY)
            throw new IOException("Selecione um contexto diário. MONTHLY não aceita registros diários.");
        return TemporalPaths.Context(template, date, true);
    }

    public JournalSnapshot Load(string workspace, DirectoryTemplate template, DateTime date)
    {
        var boundary = new WorkspaceBoundary(workspace);
        var directory = DayDirectory(template, date);
        var relative = Path.Combine(directory, "resumo.md");
        using var lease = boundary.Lock(relative, allowMissing: true);
        var path = boundary.Resolve(relative);
        if (Directory.Exists(path)) throw new IOException("Um diretório ocupa resumo.md.");
        if (!File.Exists(path)) return new(workspace, directory, "", null);
        var bytes = ReadBytes(path);
        return new(workspace, directory, Decode(bytes), Hash(bytes));
    }

    public static string Initial(DateTime date) => $"# {date:yyyy-MM-dd}\n\n## Atividades\n\n- \n\n## Observações\n\n\n## Tags\n\n";
    public static string ReadLocal(string path) => Decode(ReadBytes(path));
    private static string Decode(byte[] bytes) => new UTF8Encoding(false, true).GetString(bytes).TrimStart('\uFEFF');
    private static byte[] ReadBytes(string path)
    {
        using var stream = WorkspaceBoundary.OpenLocalRead(path);
        if (stream.Length > MaxBytes) throw new IOException("Markdown acima de 2 MiB; utilize um editor externo.");
        using var buffer = new MemoryStream();
        var block = new byte[8192];
        int read;
        while ((read = stream.Read(block)) > 0)
        {
            if (buffer.Length + read > MaxBytes) throw new IOException("Markdown acima de 2 MiB.");
            buffer.Write(block, 0, read);
        }
        return buffer.ToArray();
    }
    private static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));

    public JournalSnapshot Save(JournalSnapshot snapshot, string content, bool createDirectory)
    {
        if (string.IsNullOrWhiteSpace(content) || !HasEntry(content)) throw new IOException("Informe uma atividade, observação ou tag antes de salvar.");
        var bytes = new UTF8Encoding(false, true).GetBytes(content);
        if (bytes.Length > MaxBytes) throw new IOException("Markdown acima de 2 MiB.");
        var boundary = new WorkspaceBoundary(snapshot.Workspace);
        var relative = Path.Combine(WorkspaceBoundary.ValidateRelative(snapshot.Directory, false), "resumo.md");
        using var ancestors = boundary.Lock(snapshot.Directory, allowMissing: true);
        var directory = boundary.Resolve(snapshot.Directory);
        if (!Directory.Exists(directory))
        {
            if (!createDirectory) throw new IOException("Confirme a criação da pasta diária.");
            new DirectoryService().Create(new(snapshot.Workspace, [snapshot.Directory]));
        }
        using var parent = boundary.Lock(snapshot.Directory);
        var path = boundary.Resolve(relative);
        using (var target = boundary.Lock(relative, allowMissing: true))
        {
            if (Directory.Exists(path)) throw new IOException("Um diretório ocupa resumo.md.");
            var current = File.Exists(path) ? Hash(ReadBytes(path)) : null;
            if (current != snapshot.Revision) throw new JournalConflictException("Conflito: resumo.md mudou externamente. Texto mantido no editor; consulte/recarregue a versão atual antes de salvar.");
        }
        var partial = Path.Combine(directory, $".workdir-{Guid.NewGuid():N}.partial");
        try
        {
            using (var output = new FileStream(partial, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            { output.Write(bytes); output.Flush(true); }
            if (snapshot.Revision is null) File.Move(partial, path, false);
            else
            {
                using (var target = boundary.Lock(relative))
                {
                    if (Hash(ReadBytes(path)) != snapshot.Revision)
                        throw new JournalConflictException("Conflito: resumo.md mudou durante a gravação. Versão atual preservada; edição mantida.");
                }
                // Atomic publication retains the replaced bytes, including a concurrent rename by an external editor.
                var backup = Path.Combine(directory, $".workdir-{Guid.NewGuid():N}.previous.md");
                File.Replace(partial, path, backup);
                if (Hash(ReadBytes(backup)) != snapshot.Revision)
                    throw new JournalConflictException($"Conflito durante publicação. Versão externa preservada em {boundary.Relative(backup)}; texto mantido no editor. Recarregue e reconcilie as versões.");
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        { throw new IOException($"{ex.Message}\nSe presente, gravação incompleta preservada em {boundary.Relative(partial)}.", ex); }
        return snapshot with { Content = content, Revision = Hash(bytes) };
    }

    private static bool HasEntry(string text) => text.Split('\n').Any(line =>
        !string.IsNullOrWhiteSpace(line) && !line.TrimStart().StartsWith("# ") && !line.TrimStart().StartsWith("## ") && line.Trim() != "-");
}
