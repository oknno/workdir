using System.Text.RegularExpressions;

namespace Workdir.Services;

public static class MarkdownTags
{
    public static string[] Parse(string text) => Regex.Matches(text, @"(?<![\p{L}\p{N}_#])#([\p{L}\p{N}_-]+)")
        .Select(m => m.Groups[1].Value).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
}
