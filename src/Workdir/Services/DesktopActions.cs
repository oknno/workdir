using System.Windows;
using Microsoft.Win32;

namespace Workdir.Services;

public interface IDesktopActions
{
    string? PickSource();
    bool Confirm(string title, string text);
    string? PickDirectory(string initialDirectory) => null;
}

public sealed class DesktopActions : IDesktopActions
{
    public string? PickDirectory(string initialDirectory)
    {
        var dialog = new OpenFolderDialog { Title = "Selecionar pasta dentro do workspace", InitialDirectory = initialDirectory };
        return dialog.ShowDialog(Application.Current.MainWindow) == true ? dialog.FolderName : null;
    }
    public string? PickSource()
    {
        var dialog = new OpenFileDialog { Title = "Selecionar documento para copiar", CheckFileExists = true, Multiselect = false };
        return dialog.ShowDialog(Application.Current.MainWindow) == true ? dialog.FileName : null;
    }

    public bool Confirm(string title, string text) => MessageBox.Show(Application.Current.MainWindow,
        text, title, MessageBoxButton.OKCancel, MessageBoxImage.Question, MessageBoxResult.Cancel) == MessageBoxResult.OK;
}
