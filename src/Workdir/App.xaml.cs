using System.Windows;
using Workdir.Services;
using Workdir.ViewModels;
using Workdir.Views;

namespace Workdir;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var settings = new SettingsService(SettingsService.DefaultFilePath);
        MainWindow = new MainWindow(new MainViewModel(settings, new WorkspacePicker()));
        MainWindow.Show();
    }
}
