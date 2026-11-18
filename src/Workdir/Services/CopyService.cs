using System.IO;
using System.Security.Cryptography;
using Workdir.Models;

namespace Workdir.Services;

public sealed class CopyService
{
    public CopyPlan Preview(string workspace, string source, string destinationDirectory, string name, bool allowOnline = false)
    {
        if (!Path.IsPathFullyQualified(source)) throw new IOException("Selecione um arquivo de origem absoluto.");
        NamingService.ValidateFileName(name, source);
        var boundary = new WorkspaceBoundary(workspace);
        using var destinationLease = boundary.Lock(destinationDirectory);
        using var sourceLease = WorkspaceBoundary.LockAbsolute(source);
        WorkspaceBoundary.RequireLocalFile(source, allowOnline);
        var destination = boundary.Resolve(destinationDirectory);
        if (!Directory.Exists(destination)) throw new DirectoryNotFoundException("Selecione um diretório de destino existente.");
        var final = Path.Combine(destination, name);
        if (Path.GetFullPath(source).Equals(final, StringComparison.OrdinalIgnoreCase))
            throw new IOException("Origem e destino são iguais. Escolha outro nome ou destino.");
        if (File.Exists(final) || Directory.Exists(final))
        {
            var revision = NamingService.SuggestRevision(name, candidate =>
                File.Exists(Path.Combine(destination, candidate)) || Directory.Exists(Path.Combine(destination, candidate)));
            throw new IOException($"Nome já existente. Sugestão: {revision}. Edite o nome e confira a prévia novamente.");
        }
        return new(boundary.Root, Path.GetFullPath(source), boundary.Relative(destination), name, allowOnline);
    }

    public CopyResult Copy(CopyPlan confirmedPlan)
    {
        var plan = Preview(confirmedPlan.Workspace, confirmedPlan.Source,
            confirmedPlan.DestinationDirectory, confirmedPlan.FileName, confirmedPlan.AllowOnline);
        var boundary = new WorkspaceBoundary(plan.Workspace);
        using var destinationLease = boundary.Lock(plan.DestinationDirectory);
        using var sourceLease = WorkspaceBoundary.LockAbsolute(plan.Source);
        WorkspaceBoundary.RequireLocalFile(plan.Source, plan.AllowOnline);
        var partial = Path.Combine(boundary.Resolve(plan.DestinationDirectory), $".workdir-{Guid.NewGuid():N}.partial");
        var created = false;
        try
        {
            // Deny concurrent writers/deletion of the source while streaming and verifying.
            using var source = new FileStream(plan.Source, FileMode.Open, FileAccess.Read, FileShare.Read);
            byte[] expected;
            long length;
            using (var destination = new FileStream(partial, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None))
            {
                created = true;
                using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
                var buffer = new byte[128 * 1024];
                int read;
                while ((read = source.Read(buffer)) > 0)
                {
                    destination.Write(buffer, 0, read);
                    hash.AppendData(buffer, 0, read);
                }
                destination.Flush(flushToDisk: true);
                length = destination.Length;
                expected = hash.GetHashAndReset();
                destination.Position = 0;
                if (length != source.Length || !CryptographicOperations.FixedTimeEquals(expected, SHA256.HashData(destination)))
                    throw new IOException("Falha na verificação de integridade.");
            }
            // The final name is published only after validation. No overwrite overload is used.
            File.Move(partial, plan.FinalPath, overwrite: false);
            return new(plan.FinalPath, length, Convert.ToHexString(expected));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new IOException(created
                ? $"Cópia não concluída. Origem preservada. Se presente, o arquivo parcial foi mantido para inspeção manual: {partial}. {ex.Message}"
                : $"Cópia não iniciada. Origem preservada. {ex.Message}", ex);
        }
    }
}
