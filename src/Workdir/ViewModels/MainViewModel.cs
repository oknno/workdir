using System.ComponentModel;
using System.Windows.Input;
using Workdir.Services;

namespace Workdir.ViewModels;

public sealed class MainViewModel : INotifyPropertyChanged
{
    private readonly SettingsService _settings;
    private readonly IWorkspacePicker _picker;
    private string? _workspacePath;
    private string _message = "";
    private bool _isReady;

    public MainViewModel(SettingsService settings, IWorkspacePicker picker, OrganizationViewModel? organization = null)
    {
        _settings = settings;
        _picker = picker;
        Organization = organization;
        SelectWorkspaceCommand = new RelayCommand(SelectWorkspace);
        ReloadCommand = new RelayCommand(() => { if (Organization?.IsBusy != true && Organization?.CanLeaveProductivity() != false) Apply(_settings.Load()); });
        Apply(_settings.Load());
    }

    public string WorkspaceDisplay => _workspacePath ?? "(não configurado)";
    public string Message => _message;
    public string Status => _isReady ? "READY" : "CONFIGURAÇÃO NECESSÁRIA";
    public string Today => DateTime.Today.ToString("yyyy-MM-dd");
    public OrganizationViewModel? Organization { get; }
    public ICommand SelectWorkspaceCommand { get; }
    public ICommand ReloadCommand { get; }
    public event PropertyChangedEventHandler? PropertyChanged;

    private void SelectWorkspace()
    {
        if (Organization?.IsBusy == true || Organization?.CanLeaveProductivity() == false) return;
        var path = _picker.Pick();
        if (path is null)
            _message = "Seleção cancelada. Configuração mantida.";
        else
        {
            var result = _settings.Save(path);
            // Preserve the persisted state when a selection cannot be saved.
            Apply(result.IsReady ? result : _settings.Load());
            _message = result.Message;
        }
        Notify();
    }

    private void Apply(SettingsResult result)
    {
        _workspacePath = result.WorkspacePath;
        _message = result.Message;
        _isReady = result.IsReady;
        Organization?.SetWorkspace(result.IsReady ? result.WorkspacePath : null);
        Notify();
    }

    private void Notify() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null));
}
