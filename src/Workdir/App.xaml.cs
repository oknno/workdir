using System.Windows;
using System.IO;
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
        var local = Path.GetDirectoryName(SettingsService.DefaultFilePath)!;
        var organization = new OrganizationViewModel(new TemplateService(Path.Combine(local, "templates.json")),
            new OrganizationOptionsService(Path.Combine(local, "organization.json")), new DesktopActions());
        MainWindow = new MainWindow(new MainViewModel(settings, new WorkspacePicker(), organization));
        MainWindow.Show();
    }
}
