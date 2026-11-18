using Microsoft.Win32;
using System.Windows;

namespace Workdir.Services;

public interface IWorkspacePicker
{
    string? Pick();
}

public sealed class WorkspacePicker : IWorkspacePicker
{
    public string? Pick()
    {
        var dialog = new OpenFolderDialog
        {
            Title = "Selecionar diretório de trabalho existente",
            Multiselect = false
        };
        return dialog.ShowDialog(Application.Current.MainWindow) == true ? dialog.FolderName : null;
    }
}
