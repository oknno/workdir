using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace Workdir.Services;

public static class NamingService
{
    public const string DefaultPattern = "{date}_{subject}_{description}";

    public static void ValidateComponent(string name)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Length > 255 || name is "." or ".."
            || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0
            || name.EndsWith(' ') || name.EndsWith('.'))
            throw new IOException("Nome inválido: use somente um componente, sem caminhos ou ponto/espaço final.");
        var stem = name.Split('.')[0].TrimEnd(' ').ToUpperInvariant();
        if (stem is "CON" or "PRN" or "AUX" or "NUL" or "CLOCK$" or "CONIN$" or "CONOUT$"
            || Regex.IsMatch(stem, @"^(COM|LPT)[1-9¹²³]$", RegexOptions.CultureInvariant))
            throw new IOException("Nome reservado do Windows.");
    }

    public static void ValidatePattern(string pattern)
    {
        if (string.IsNullOrWhiteSpace(pattern) || pattern.Length > 150
            || !pattern.Contains("{date}") || !pattern.Contains("{subject}"))
            throw new IOException("O padrão deve conter {date} e {subject}; {description} é opcional.");
        var sample = pattern.Replace("{date}", "2026-01-01").Replace("{subject}", "ASSUNTO")
            .Replace("{description}", "DESCRICAO");
        if (sample.Contains('{') || sample.Contains('}')) throw new IOException("Token de nomenclatura desconhecido.");
        ValidateComponent(sample);
    }

    public static string Suggest(DateTime date, string subject, string description, string source, string pattern)
    {
        ValidatePattern(pattern);
        var normalizedSubject = Normalize(subject);
        if (normalizedSubject.Length == 0) throw new IOException("Informe o assunto/contexto.");
        var stem = pattern.Replace("{date}", date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture))
            .Replace("{subject}", normalizedSubject).Replace("{description}", Normalize(description));
        stem = Regex.Replace(stem, "_+", "_").Trim('_', '-', ' ');
        var name = stem + Path.GetExtension(source);
        ValidateFileName(name, source);
        return name;
    }

    public static void ValidateFileName(string name, string source)
    {
        ValidateComponent(name);
        if (!string.Equals(Path.GetExtension(name), Path.GetExtension(source), StringComparison.Ordinal))
            throw new IOException("A extensão original deve ser preservada, inclusive maiúsculas/minúsculas.");
    }

    public static string SuggestRevision(string name, Func<string, bool> exists)
    {
        ValidateComponent(name);
        if (!exists(name)) return name;
        var extension = Path.GetExtension(name);
        var stem = Path.GetFileNameWithoutExtension(name);
        var match = Regex.Match(stem, @"^(.*)_R(\d+)$", RegexOptions.CultureInvariant);
        var first = 2;
        if (match.Success && int.TryParse(match.Groups[2].Value, out var revision) && revision < 10000)
        {
            stem = match.Groups[1].Value;
            first = Math.Max(2, revision + 1);
        }
        for (var index = first; index <= 10000; index++)
        {
            var candidate = $"{stem}_R{index:00}{extension}";
            ValidateComponent(candidate);
            if (!exists(candidate)) return candidate;
        }
        throw new IOException("Não foi possível sugerir uma revisão disponível.");
    }

    private static string Normalize(string value)
    {
        var result = new StringBuilder();
        foreach (var character in value.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(character) == UnicodeCategory.NonSpacingMark) continue;
            result.Append(char.IsLetterOrDigit(character) || character is '-' or '_' ? character : '_');
        }
        return Regex.Replace(result.ToString().ToUpperInvariant(), "_+", "_").Trim('_');
    }
}
