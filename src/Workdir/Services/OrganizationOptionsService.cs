using System.IO;
using Workdir.Models;

namespace Workdir.Services;

public sealed class OrganizationOptionsService(string filePath)
{
    private readonly LocalJsonFile<OrganizationOptions> _file = new(filePath);
    public OrganizationOptions Load()
    {
        var options = _file.Read(new OrganizationOptions());
        Validate(options);
        return options;
    }

    public void Save(OrganizationOptions options)
    {
        Validate(options);
        if (options.TemporaryDirectory is not null)
        {
            var boundary = new WorkspaceBoundary(options.TemporaryWorkspace!);
            using var lease = boundary.Lock(options.TemporaryDirectory);
            if (!Directory.Exists(boundary.Resolve(options.TemporaryDirectory)))
                throw new DirectoryNotFoundException("Diretório temporário indisponível.");
        }
        _file.Write(options);
    }

    private static void Validate(OrganizationOptions options)
    {
        NamingService.ValidatePattern(options.NamingPattern);
        if (options.TemporaryDirectory is not null)
        {
            WorkspaceBoundary.ValidateRelative(options.TemporaryDirectory, allowRoot: false);
            if (string.IsNullOrWhiteSpace(options.TemporaryWorkspace)
                || !Path.IsPathFullyQualified(options.TemporaryWorkspace))
                throw new InvalidDataException("Workspace da área temporária inválido.");
        }
    }
}
