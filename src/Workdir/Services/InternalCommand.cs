using System.Globalization;
using System.IO;

namespace Workdir.Services;

public sealed record InternalCommand(string Name, string Argument)
{
    public static InternalCommand Parse(string text)
    {
        var parts = text.Trim().Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
        var name = parts.FirstOrDefault()?.ToLowerInvariant() ?? "";
        var argument = parts.Length == 2 ? parts[1].Trim() : "";
        var valid = name switch
        {
            "buscar" => argument.Length > 0,
            "dia" => DateTime.TryParseExact(argument, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _),
            "hoje" or "explorar" or "templates" or "temp" or "diario" or "ajuda" => argument.Length == 0,
            _ => false
        };
        if (!valid) throw new IOException("Comando inválido. Use ajuda para consultar os comandos internos.");
        return new(name, argument);
    }
}
