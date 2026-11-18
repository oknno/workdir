using System.IO;
using Workdir.Models;

namespace Workdir.Services;

public sealed class TemplateService(string filePath)
{
    private readonly LocalJsonFile<DirectoryTemplate[]> _file = new(filePath);

    public DirectoryTemplate[] Load()
    {
        var templates = _file.Read([]);
        foreach (var template in templates) Validate(template);
        if (templates.Select(t => t.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count() != templates.Length)
            throw new InvalidDataException("Templates com nomes duplicados.");
        return templates;
    }

    public void Save(DirectoryTemplate template, string? originalName = null)
    {
        Validate(template);
        var templates = Load().ToList();
        if (templates.Any(t => t.Name.Equals(template.Name, StringComparison.OrdinalIgnoreCase)
            && !t.Name.Equals(originalName, StringComparison.OrdinalIgnoreCase)))
            throw new IOException("Já existe um template com esse nome.");
        if (originalName is not null)
        {
            var index = templates.FindIndex(t => t.Name.Equals(originalName, StringComparison.OrdinalIgnoreCase));
            if (index < 0) throw new IOException("Template original não encontrado. Recarregue a lista.");
            templates[index] = template;
        }
        else templates.Add(template);
        _file.Write(templates.ToArray());
    }

    public static void Validate(DirectoryTemplate? template)
    {
        if (template is null || string.IsNullOrWhiteSpace(template.Name) || template.Name.Length > 100
            || template.Subdirectories is null || template.Subdirectories.Length > 200)
            throw new InvalidDataException("Template inválido: informe nome e até 200 subdiretórios.");
        WorkspaceBoundary.ValidateRelative(template.Destination, allowRoot: false);
        if (template.CreationMode is { } mode && !Enum.IsDefined(mode))
            throw new InvalidDataException("Modo de criação desconhecido.");
        foreach (var directory in template.Subdirectories)
            WorkspaceBoundary.ValidateRelative(directory, allowRoot: false);
        _ = TemporalPaths.Context(template, new DateTime(2026, 3, 18), daily: true);
    }
}
