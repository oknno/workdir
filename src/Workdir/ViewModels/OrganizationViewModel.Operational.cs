using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Windows.Input;
using Workdir.Models;
using Workdir.Services;

namespace Workdir.ViewModels;

// Sprint 02.1: presentation behavior around the existing services and commands.
public sealed partial class OrganizationViewModel
{
    private string _temporalPattern = "{year}-{month}", _dailyDirectory = "", _monthCulture = "pt-BR";
    private bool _updatingAutomatic, _settingSuggestion, _nameEdited;
    private CopyPlan? _livePlan;
    private string _livePreview = "Selecione um arquivo e um destino existente.";
    private int _activeForm, _selectedSection;

    public string TemporalPattern { get => _temporalPattern; set => Set(ref _temporalPattern, value); }
    public string DailyDirectory { get => _dailyDirectory; set => Set(ref _dailyDirectory, value); }
    public string MonthCulture { get => _monthCulture; set => Set(ref _monthCulture, value); }
    public string CurrentDate => DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    public ObservableCollection<string> RelevantDirectories { get; } = [];
    public string? SelectedRelevantDirectory { get; set; }
    public bool ShowSaving => _activeForm == 1;
    public bool ShowStructure => _activeForm == 2;
    public bool ShowOverview => _activeForm == 0;
    public bool CanSave => _livePlan is not null && !_isBusy;
    public string LiveCopyPreview => _livePreview;
    public bool NameWasEdited => _nameEdited;
    public int ActiveForm { get => _activeForm; set { _activeForm = value; NotifyAll(); } }
    public int SelectedSection
    {
        get => _selectedSection;
        set
        {
            if (_selectedSection == value) return;
            _selectedSection = value;
            if (value == 2) Run(() => Navigate(_currentDirectory));
            else if (value == 3) Run(LoadTemporary);
            else if (value == 0) RefreshRelevantDirectories();
            NotifyAll();
        }
    }

    public ICommand SaveCommand { get; }
    public ICommand AddFileCommand { get; }
    public ICommand ShowStructureCommand { get; }
    public ICommand CloseFormCommand { get; }
    public ICommand OpenDayCommand { get; }
    public ICommand OpenRelevantCommand { get; }
    public ICommand ResetSuggestedNameCommand { get; }
    public ICommand PickTemplateDestinationCommand { get; }
    public ICommand PickCopyDestinationCommand { get; }
    public ICommand PickTemporaryCommand { get; }

    private void OnOperationalInputChanged(string? name)
    {
        if (_updatingAutomatic) return;
        if (name == nameof(FileName) && !_settingSuggestion) _nameEdited = true;
        if (name is nameof(Source) or nameof(Destination) or nameof(ContextDate) or nameof(Subject)
            or nameof(Description) or nameof(FileName)) UpdateAutomaticCopy();
        if (name == nameof(SelectedTemplate)) RefreshRelevantDirectories();
    }

    private void SetSuggestedName(string name)
    {
        _settingSuggestion = true;
        try { FileName = name; _nameEdited = false; }
        finally { _settingSuggestion = false; }
    }

    private void UpdateAutomaticCopy()
    {
        if (_updatingAutomatic) return;
        _updatingAutomatic = true;
        try
        {
            if (!_nameEdited && !string.IsNullOrWhiteSpace(Source) && !string.IsNullOrWhiteSpace(Subject))
                SetSuggestedName(NamingService.Suggest(Date(), Subject, Description, Source, _options.NamingPattern));
            UpdateLiveCopy();
        }
        catch (Exception ex) when (Expected(ex)) { _livePlan = null; _livePreview = ex.Message; }
        finally { _updatingAutomatic = false; NotifyLive(); }
    }

    private void UpdateLiveCopy()
    {
        _livePlan = null;
        try
        {
            _ = Date();
            if (string.IsNullOrWhiteSpace(Source) || string.IsNullOrWhiteSpace(Subject))
                throw new IOException("Selecione um arquivo e informe o assunto/contexto.");
            _livePlan = _copy.Preview(Workspace(), Source, Destination.Trim(), FileName, allowOnline: true);
            var online = WorkspaceBoundary.Inspect(_livePlan.Source).IsOnlineOnly;
            _livePreview = $"Destino: {_livePlan.FinalPath}\nOriginal preservado · SHA-256 · sem sobrescrita."
                + (online ? "\nArquivo online: Salvar cópia autoriza o Windows a baixar o conteúdo. Aguarde o provedor." : "");
        }
        catch (Exception ex) when (Expected(ex)) { _livePlan = null; _livePreview = ex.Message; }
        NotifyLive();
    }

    private void NotifyLive()
    {
        PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(nameof(CanSave)));
        PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(nameof(LiveCopyPreview)));
        PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(nameof(NameWasEdited)));
        if (SaveCommand is AsyncRelayCommand command) command.Refresh();
    }

    public async Task SaveAsync()
    {
        if (_isBusy) return;
        UpdateLiveCopy();
        if (_livePlan is null) { _message = _livePreview; NotifyAll(); return; }
        _copyPlan = _livePlan;
        await ConfirmCopyAsync(requireConfirmation: false);
    }

    private void PickRelative(Action<string> assign, bool allowRoot)
    {
        var boundary = new WorkspaceBoundary(Workspace());
        var selected = _desktop.PickDirectory(boundary.Root);
        if (selected is null) return;
        var relative = boundary.Relative(selected);
        WorkspaceBoundary.ValidateRelative(relative, allowRoot);
        using var lease = boundary.Lock(relative);
        if (!Directory.Exists(boundary.Resolve(relative))) throw new IOException("Selecione uma pasta existente.");
        assign(relative);
    }

    private string DayPath() => TemporalPaths.Context(SelectedTemplate ?? throw new IOException("Selecione um contexto."), DateTime.Today, true);

    private void RefreshRelevantDirectories()
    {
        RelevantDirectories.Clear();
        if (_workspace is null || SelectedTemplate is null) return;
        try
        {
            var boundary = new WorkspaceBoundary(_workspace);
            var candidates = new[] { SelectedTemplate.Destination, TemporalPaths.Context(SelectedTemplate, DateTime.Today, false), DayPath() };
            foreach (var relative in candidates.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                using var lease = boundary.Lock(relative, allowMissing: true);
                if (Directory.Exists(boundary.Resolve(relative))) RelevantDirectories.Add(relative);
            }
        }
        catch (Exception ex) when (Expected(ex)) { _message = ex.Message; }
    }
}
