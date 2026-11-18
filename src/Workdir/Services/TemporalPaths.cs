using System.Globalization;
using System.IO;
using Workdir.Models;

namespace Workdir.Services;

public static class TemporalPaths
{
    public static string Expand(string pattern, DateTime date, string culture)
    {
        if (pattern is null || pattern.Length > 300) throw new IOException("Padrão temporal inválido.");
        var language = CultureInfo.GetCultureInfo(culture);
        var result = pattern.Replace("{year}", date.ToString("yyyy", CultureInfo.InvariantCulture))
            .Replace("{month}", date.ToString("MM", CultureInfo.InvariantCulture))
            .Replace("{month_name}", language.DateTimeFormat.GetMonthName(date.Month))
            .Replace("{date}", date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        if (result.Contains('{') || result.Contains('}')) throw new IOException("Token temporal desconhecido.");
        return WorkspaceBoundary.ValidateRelative(result);
    }

    public static string Context(DirectoryTemplate template, DateTime date, bool daily)
    {
        var pattern = template.TemporalPattern ?? (template.Monthly ? "{year}-{month}" : "");
        var path = System.IO.Path.Combine(template.Destination, Expand(pattern, date, template.MonthCulture));
        return daily ? System.IO.Path.Combine(path, Expand(template.DailyDirectory, date, template.MonthCulture),
            date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)) : path;
    }
}
