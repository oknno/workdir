using System.IO;
using Workdir.Models;

namespace Workdir.Services;

public sealed record SearchQuery(string Directory = "", string Name = "", string Extension = "",
    DateTime? From = null, DateTime? Through = null, string Tags = "");
public sealed record SearchResult(WorkspaceEntry[] Entries, int Skipped, bool Truncated);

public sealed class SearchService
{
    public Task<SearchResult> SearchAsync(string workspace, SearchQuery query, CancellationToken cancellation = default) =>
        Task.Run(() => Search(workspace, query, cancellation), cancellation);

    private static SearchResult Search(string workspace, SearchQuery query, CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        var boundary = new WorkspaceBoundary(workspace);
        using var scope = boundary.Lock(query.Directory);
        if (query.From > query.Through) throw new IOException("Intervalo de datas inválido.");
        var tags = MarkdownTags.Parse(query.Tags);
        if (!string.IsNullOrWhiteSpace(query.Tags) && tags.Length == 0) throw new IOException("Use tags como #analise.");
        var pending = new Stack<string>();
        pending.Push(query.Directory);
        var results = new List<WorkspaceEntry>();
        var skipped = 0;
        while (pending.TryPop(out var relative))
        {
            cancellation.ThrowIfCancellationRequested();
            try
            {
                using var lease = boundary.Lock(relative);
                foreach (var info in new DirectoryInfo(boundary.Resolve(relative)).EnumerateFileSystemInfos())
                {
                    cancellation.ThrowIfCancellationRequested();
                    try
                    {
                        var path = boundary.Relative(info.FullName);
                        using var item = boundary.Lock(path);
                        var metadata = WorkspaceBoundary.Inspect(info.FullName);
                        if (metadata.IsUnsafe || info.Name.StartsWith("~$", StringComparison.Ordinal)) { skipped++; continue; }
                        var directory = (metadata.Attributes & FileAttributes.Directory) != 0;
                        // Online directory enumeration may ask the provider to populate its children.
                        if (directory && !metadata.IsOnlineOnly) pending.Push(path);
                        else if (directory) skipped++;
                        if (!info.Name.Contains(query.Name, StringComparison.OrdinalIgnoreCase)) continue;
                        if (query.Extension.Length > 0 && (directory || !info.Extension.Equals("." + query.Extension.TrimStart('.'), StringComparison.OrdinalIgnoreCase))) continue;
                        if (query.From is { } from && info.LastWriteTime.Date < from.Date || query.Through is { } through && info.LastWriteTime.Date > through.Date) continue;
                        if (tags.Length > 0)
                        {
                            if (directory || !info.Extension.Equals(".md", StringComparison.OrdinalIgnoreCase)) continue;
                            if (metadata.IsOnlineOnly || ((FileInfo)info).Length > JournalService.MaxBytes) { skipped++; continue; }
                            var text = JournalService.ReadLocal(info.FullName);
                            var found = MarkdownTags.Parse(text);
                            if (!tags.All(tag => found.Contains(tag, StringComparer.OrdinalIgnoreCase))) continue;
                        }
                        results.Add(new(info.Name, path, directory ? "diretório" : info.Extension, directory ? null : ((FileInfo)info).Length,
                            info.LastWriteTime, directory, false));
                        if (results.Count >= 5000) return new(results.ToArray(), skipped, true);
                    }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException) { skipped++; }
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { skipped++; }
        }
        return new(results.ToArray(), skipped, false);
    }
}
