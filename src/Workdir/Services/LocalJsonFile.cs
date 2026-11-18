using System.IO;
using System.Text.Json;

namespace Workdir.Services;

// Local configuration only. Never used to write a document in the workspace.
internal sealed class LocalJsonFile<T>(string path)
{
    public T Read(T fallback)
    {
        try
        {
            return JsonSerializer.Deserialize<T>(File.ReadAllText(path))
                ?? throw new InvalidDataException($"{Path.GetFileName(path)}: configuração JSON vazia ou inválida.");
        }
        catch (FileNotFoundException) { return fallback; }
        catch (DirectoryNotFoundException) { return fallback; }
        catch (JsonException ex) { throw new InvalidDataException($"{Path.GetFileName(path)}: configuração JSON inválida. O arquivo foi preservado.", ex); }
    }

    public void Write(T value)
    {
        var directory = Path.GetDirectoryName(Path.GetFullPath(path))!;
        Directory.CreateDirectory(directory);
        var temporary = Path.Combine(directory, $"{Guid.NewGuid():N}.tmp");
        try
        {
            File.WriteAllText(temporary, JsonSerializer.Serialize(value, new JsonSerializerOptions { WriteIndented = true }));
            File.Move(temporary, path, overwrite: true);
        }
        finally
        {
            try { File.Delete(temporary); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
