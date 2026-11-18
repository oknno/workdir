using System.Globalization;
using System.IO;
using Workdir.Models;

namespace Workdir.Services;

public sealed class DirectoryService
{
    public DirectoryPlan Preview(string workspace, DirectoryTemplate template, DateTime date, bool daily)
    {
        TemplateService.Validate(template);
        var boundary = new WorkspaceBoundary(workspace);
        var destination = TemporalPaths.Context(template, date, daily);
        // Template subdirectories belong to the monthly/context structure, never to a day.
        var subdirectories = daily ? Enumerable.Empty<string>() : template.Subdirectories.Select(p => Path.Combine(destination, p));
        var paths = new[] { destination }.Concat(subdirectories)
            .SelectMany(Ancestors).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        ValidatePlan(boundary, paths);
        return new(boundary.Root, paths, destination);
    }

    public void Create(DirectoryPlan plan)
    {
        var boundary = new WorkspaceBoundary(plan.Workspace);
        ValidatePlan(boundary, plan.RelativeDirectories);
        foreach (var relative in plan.RelativeDirectories)
        {
            // Create one component at a time; hold all existing ancestors throughout each step.
            var current = "";
            foreach (var part in WorkspaceBoundary.ValidateRelative(relative, allowRoot: false).Split('\\'))
            {
                using var parent = boundary.Lock(current);
                current = Path.Combine(current, part);
                using var candidate = boundary.Lock(current, allowMissing: true);
                Directory.CreateDirectory(boundary.Resolve(current));
            }
        }
    }

    private static void ValidatePlan(WorkspaceBoundary boundary, string[] paths)
    {
        if (paths is null || paths.Length is 0 or > 2000) throw new IOException("Estrutura inválida ou acima de 2.000 diretórios.");
        foreach (var relative in paths)
        {
            WorkspaceBoundary.ValidateRelative(relative, allowRoot: false);
            using var lease = boundary.Lock(relative, allowMissing: true);
            var path = boundary.Resolve(relative);
            if (File.Exists(path)) throw new IOException("Um arquivo ocupa o caminho de um diretório previsto.");
        }
    }

    private static IEnumerable<string> Ancestors(string relative)
    {
        var current = "";
        foreach (var component in WorkspaceBoundary.ValidateRelative(relative, allowRoot: false).Split('\\'))
        {
            current = Path.Combine(current, component);
            yield return current;
        }
    }
}
