using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using System.Security;
using System.Windows.Input;
using Workdir.Models;
using Workdir.Services;

namespace Workdir.ViewModels;

public sealed partial class OrganizationViewModel : INotifyPropertyChanged
{
    private readonly TemplateService _templates;
    private readonly OrganizationOptionsService _optionsService;
    private readonly IDesktopActions _desktop;
    private readonly DirectoryService _directories = new();
    private readonly ExplorerService _explorer = new();
    private readonly CopyService _copy = new();
    private string? _workspace;
    private OrganizationOptions _options = new();
    private DirectoryPlan? _directoryPlan;
    private CopyPlan? _copyPlan;
    private readonly Stack<string> _history = new();
    private string _currentDirectory = "";
    private string? _editingName;
    private DirectoryTemplate? _selectedTemplate;
    private string _templateName = "", _templateDestination = "", _subdirectories = "";
    private bool _monthly = true;
    private string _date = DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    private string _month = DateTime.Today.ToString("yyyy-MM", CultureInfo.InvariantCulture);
    private string _source = "", _destination = "", _subject = "", _description = "", _fileName = "";
    private string _browsePath = "", _temporaryPath = "", _namingPattern = NamingService.DefaultPattern;
    private string _preview = "Nenhuma operação preparada.", _message = "Selecione um contexto/template para começar.";
    private bool _isBusy;

    public OrganizationViewModel(TemplateService templates, OrganizationOptionsService options, IDesktopActions desktop)
    {
        _templates = templates;
        _optionsService = options;
        _desktop = desktop;
        InitializeProductivity();
        NewTemplateCommand = Command(NewTemplate);
        SaveTemplateCommand = Command(SaveTemplate);
        PreviewMonthCommand = Command(() => PrepareDirectories(daily: false));
        PreviewDayCommand = Command(() => PrepareDirectories(daily: true));
        PreviewStructureCommand = Command(PrepareSelectedDirectories);
        CreateDirectoriesCommand = Command(ConfirmDirectories);
        BrowseCommand = Command(() => Navigate(BrowsePath));
        BackCommand = Command(Back);
        ParentCommand = Command(() => Navigate(ParentPath()));
        OpenEntryCommand = Command(OpenEntry);
        OpenExplorerCommand = Command(() => _explorer.Open(Workspace(), _currentDirectory));
        DestinationHereCommand = Command(() => Destination = _currentDirectory);
        RefreshTemporaryCommand = Command(LoadTemporary);
        UseTemporaryCommand = Command(UseTemporary);
        ChooseSourceCommand = Command(() => { var path = _desktop.PickSource(); if (path is not null) Source = path; });
        SuggestNameCommand = Command(SuggestName);
        PreviewCopyCommand = Command(PrepareCopy);
        ConfirmCopyCommand = new AsyncRelayCommand(() => ConfirmCopyAsync());
        SaveCommand = new AsyncRelayCommand(SaveAsync, () => CanSave);
        AddFileCommand = Command(() => { ActiveForm = 1; var path = _desktop.PickSource(); if (path is not null) Source = path; });
        ShowStructureCommand = Command(() => { ActiveForm = 2; PrepareSelectedDirectories(); });
        CloseFormCommand = Command(() => ActiveForm = 0);
        OpenDayCommand = Command(() => _explorer.Open(Workspace(), DayPath()));
        OpenRelevantCommand = Command(() => _explorer.Open(Workspace(), SelectedRelevantDirectory ?? throw new IOException("Selecione uma pasta.")));
        ResetSuggestedNameCommand = Command(() => { _nameEdited = false; UpdateAutomaticCopy(); });
        PickTemplateDestinationCommand = Command(() => PickRelative(value => TemplateDestination = value, false));
        PickCopyDestinationCommand = Command(() => PickRelative(value => Destination = value, true));
        PickTemporaryCommand = Command(() => PickRelative(value => TemporaryPath = value, false));
        SaveOptionsCommand = Command(SaveOptions);
        ReloadLocalCommand = Command(LoadLocal);
        LoadLocal();
    }

    public ObservableCollection<DirectoryTemplate> Templates { get; } = [];
    public ObservableCollection<WorkspaceEntry> Entries { get; } = [];
    public ObservableCollection<WorkspaceEntry> TemporaryEntries { get; } = [];
    public WorkspaceEntry? SelectedEntry { get; set; }
    public WorkspaceEntry? SelectedTemporaryEntry { get; set; }
    public DirectoryTemplate? SelectedTemplate
    {
        get => _selectedTemplate;
        set
        {
            if (!Set(ref _selectedTemplate, value)) return;
            if (value is null) return;
            _editingName = value.Name;
            TemplateName = value.Name;
            TemplateDestination = value.Destination;
            Subdirectories = string.Join(Environment.NewLine, value.Subdirectories);
            Monthly = value.Monthly;
            TemporalPattern = value.TemporalPattern ?? (value.Monthly ? "{year}-{month}" : "");
            DailyDirectory = value.DailyDirectory;
            MonthCulture = value.MonthCulture;
            TemplateMode = CreationModes.First(choice => choice.Value == value.CreationMode);
            Subject = value.Name;
            // The destination must already exist before a copy can be confirmed.
            Destination = value.Destination;
            if (RelevantDirectories.LastOrDefault() is { } existing) Destination = existing;
            NotifyAll();
        }
    }

    public string TemplateName { get => _templateName; set => Set(ref _templateName, value); }
    public string TemplateDestination { get => _templateDestination; set => Set(ref _templateDestination, value); }
    public string Subdirectories { get => _subdirectories; set => Set(ref _subdirectories, value); }
    public bool Monthly { get => _monthly; set => Set(ref _monthly, value); }
    public string ContextDate { get => _date; set => Set(ref _date, value); }
    public string ContextMonth { get => _month; set => Set(ref _month, value); }
    public string Source { get => _source; set => Set(ref _source, value); }
    public string Destination { get => _destination; set => Set(ref _destination, value); }
    public string Subject { get => _subject; set => Set(ref _subject, value); }
    public string Description { get => _description; set => Set(ref _description, value); }
    public string FileName { get => _fileName; set => Set(ref _fileName, value); }
    public string BrowsePath { get => _browsePath; set => Set(ref _browsePath, value); }
    public string TemporaryPath { get => _temporaryPath; set => Set(ref _temporaryPath, value); }
    public string NamingPattern { get => _namingPattern; set => Set(ref _namingPattern, value); }
    public string Preview => _preview;
    public string Message => _message;
    public bool IsBusy => _isBusy;
    public bool IsIdle => !_isBusy;
    public string CurrentDirectory => _currentDirectory.Length == 0 ? "(raiz do workspace)" : _currentDirectory;

    public ICommand NewTemplateCommand { get; }
    public ICommand SaveTemplateCommand { get; }
    public ICommand PreviewMonthCommand { get; }
    public ICommand PreviewDayCommand { get; }
    public ICommand CreateDirectoriesCommand { get; }
    public ICommand BrowseCommand { get; }
    public ICommand BackCommand { get; }
    public ICommand ParentCommand { get; }
    public ICommand OpenEntryCommand { get; }
    public ICommand OpenExplorerCommand { get; }
    public ICommand DestinationHereCommand { get; }
    public ICommand RefreshTemporaryCommand { get; }
    public ICommand UseTemporaryCommand { get; }
    public ICommand ChooseSourceCommand { get; }
    public ICommand SuggestNameCommand { get; }
    public ICommand PreviewCopyCommand { get; }
    public ICommand ConfirmCopyCommand { get; }
    public ICommand SaveOptionsCommand { get; }
    public ICommand ReloadLocalCommand { get; }
    public event PropertyChangedEventHandler? PropertyChanged;

    public void SetWorkspace(string? workspace)
    {
        ResetProductivity();
        _workspace = workspace;
        _history.Clear();
        _currentDirectory = "";
        BrowsePath = "";
        Destination = "";
        Source = "";
        Entries.Clear();
        TemporaryEntries.Clear();
        SelectedEntry = null;
        SelectedTemporaryEntry = null;
        TemporaryPath = _options.TemporaryWorkspace?.Equals(workspace, StringComparison.OrdinalIgnoreCase) == true
            ? _options.TemporaryDirectory ?? "" : "";
        Invalidate();
        RefreshRelevantDirectories();
        UpdateAutomaticCopy();
        NotifyAll();
    }

    private ICommand Command(Action action) => new RelayCommand(() => Run(action));
    private void Run(Action action)
    {
        if (_isBusy) return;
        try { action(); }
        catch (Exception ex) when (Expected(ex)) { _message = ex.Message; }
        NotifyAll();
    }

    private void LoadLocal()
    {
        try
        {
            var templates = _templates.Load();
            Templates.Clear();
            foreach (var template in templates) Templates.Add(template);
            SelectedTemplate = null;
            _editingName = null;
            _options = _optionsService.Load();
            NamingPattern = _options.NamingPattern;
            TemporaryPath = _options.TemporaryWorkspace?.Equals(_workspace, StringComparison.OrdinalIgnoreCase) == true
                ? _options.TemporaryDirectory ?? "" : "";
            _message = "Configurações locais carregadas. Crie ou selecione um template.";
        }
        catch (Exception ex) when (Expected(ex)) { _message = ex.Message; }
        Invalidate();
        UpdateAutomaticCopy();
        NotifyAll();
    }

    private void NewTemplate()
    {
        SelectedTemplate = null;
        _editingName = null;
        TemplateName = TemplateDestination = Subdirectories = "";
        Monthly = true;
        TemplateMode = CreationModes.First(choice => choice.Value == TemporalCreationMode.MONTHLY);
        TemporalPattern = "{year}-{month}";
        DailyDirectory = "";
        MonthCulture = "pt-BR";
        _message = "Novo template: preencha nome, destino relativo e uma subpasta por linha.";
    }

    private void SaveTemplate()
    {
        var template = new DirectoryTemplate(TemplateName.Trim(), TemplateDestination.Trim(),
            Subdirectories.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries), Monthly,
            TemporalPattern, DailyDirectory, MonthCulture, TemplateMode.Value);
        _templates.Save(template, _editingName);
        Templates.Clear();
        foreach (var item in _templates.Load()) Templates.Add(item);
        SelectedTemplate = Templates.First(t => t.Name == template.Name);
        _message = "Template salvo localmente. Nenhuma pasta foi criada.";
    }

    private string Workspace() => _workspace ?? throw new IOException("Configure um workspace disponível.");
    private DateTime Date() => DateTime.TryParseExact(ContextDate, "yyyy-MM-dd", CultureInfo.InvariantCulture,
        DateTimeStyles.None, out var date) ? date : throw new IOException("Data inválida. Use AAAA-MM-DD.");

    private void PrepareDirectories(bool daily)
    {
        Invalidate();
        RefreshRelevantDirectories();
        var date = daily ? Date() : DateTime.TryParseExact(ContextMonth, "yyyy-MM", CultureInfo.InvariantCulture,
            DateTimeStyles.None, out var month) ? month : throw new IOException("Mês inválido. Use AAAA-MM.");
        _directoryPlan = _directories.Preview(Workspace(), SelectedTemplate ?? throw new IOException("Selecione um template."), date, daily);
        SetDirectoryPreview(_directoryPlan);
    }

    private void ConfirmDirectories()
    {
        var plan = _directoryPlan ?? throw new IOException("Prepare uma prévia de diretórios antes de confirmar.");
        if (!_desktop.Confirm("Criar diretórios", _preview + "\n\nCriar somente estes diretórios?"))
        { _message = "Criação cancelada. Nenhuma alteração realizada."; return; }
        DirectoryCreationResult result;
        try { result = _directories.Create(plan); }
        catch (DirectoryCreationException ex) { result = ex.Result; }
        Invalidate();
        if (result.Succeeded) Destination = plan.TargetDirectory!;
        RefreshRelevantDirectories();
        _message = result.Feedback;
    }

    private void Navigate(string relative)
    {
        var normalized = WorkspaceBoundary.ValidateRelative(relative.Trim());
        var entries = _explorer.List(Workspace(), normalized);
        if (!normalized.Equals(_currentDirectory, StringComparison.OrdinalIgnoreCase)) _history.Push(_currentDirectory);
        _currentDirectory = normalized;
        BrowsePath = normalized;
        Replace(Entries, entries);
        SelectedEntry = null;
        _message = $"{entries.Length} itens. Listagem local, sem recursão.";
    }

    private void Back()
    {
        if (_history.Count == 0) throw new IOException("Não há diretório anterior.");
        var previous = _history.Peek();
        var entries = _explorer.List(Workspace(), previous);
        _history.Pop();
        _currentDirectory = previous;
        BrowsePath = previous;
        Replace(Entries, entries);
        SelectedEntry = null;
    }

    private string ParentPath() => Path.GetDirectoryName(_currentDirectory) ?? "";

    private void OpenEntry()
    {
        var entry = SelectedEntry ?? throw new IOException("Selecione um item.");
        if (entry.IsDirectory) Navigate(entry.RelativePath);
        else
        {
            var boundary = new WorkspaceBoundary(Workspace());
            using var lease = boundary.Lock(entry.RelativePath);
            var metadata = WorkspaceBoundary.Inspect(boundary.Resolve(entry.RelativePath));
            var online = metadata.Kind == ReparseKind.Cloud && metadata.IsOnlineOnly;
            if (online && !_desktop.Confirm("Arquivo online", "O Windows poderá baixar este arquivo do provedor para abri-lo. Continuar?")) return;
            _explorer.Open(Workspace(), entry.RelativePath, online);
            _message = "Arquivo encaminhado ao aplicativo padrão do Windows. Acesso online depende do provedor.";
        }
    }

    private void LoadTemporary()
    {
        if (_options.TemporaryWorkspace?.Equals(Workspace(), StringComparison.OrdinalIgnoreCase) != true
            || _options.TemporaryDirectory is null) throw new IOException("Configure a área temporária para este workspace.");
        var entries = _explorer.List(Workspace(), _options.TemporaryDirectory).Where(e => !e.IsDirectory).ToArray();
        Replace(TemporaryEntries, entries);
        SelectedTemporaryEntry = null;
        _message = $"{entries.Length} arquivos na área temporária. Nenhuma organização automática.";
    }

    private void UseTemporary()
    {
        var entry = SelectedTemporaryEntry ?? throw new IOException("Selecione um documento temporário.");
        Source = new WorkspaceBoundary(Workspace()).Resolve(entry.RelativePath);
        ActiveForm = 1;
        SelectedSection = 0;
        _message = "Origem selecionada. Em Hoje, preencha os dados e prepare a cópia.";
    }

    private void SaveOptions()
    {
        var relative = TemporaryPath.Trim();
        var options = new OrganizationOptions(NamingPattern, relative.Length == 0 ? null : relative,
            relative.Length == 0 ? null : Workspace());
        _optionsService.Save(options);
        _options = options;
        UpdateAutomaticCopy();
        _message = "Preferências salvas. Área temporária vazia significa desativada.";
    }

    private void SuggestName()
    {
        if (string.IsNullOrWhiteSpace(Source)) throw new IOException("Selecione o arquivo de origem.");
        SetSuggestedName(NamingService.Suggest(Date(), Subject, Description, Source, _options.NamingPattern));
        _message = "Nome sugerido. Você pode editá-lo mantendo a extensão original.";
    }

    private void PrepareCopy()
    {
        Invalidate();
        _ = Date();
        if (string.IsNullOrWhiteSpace(Subject)) throw new IOException("Informe o assunto/contexto.");
        _copyPlan = _copy.Preview(Workspace(), Source, Destination.Trim(), FileName);
        _preview = $"CÓPIA — original preservado\nOrigem: {_copyPlan.Source}\nDestino: {_copyPlan.FinalPath}\nVerificação: tamanho e SHA-256. Sem sobrescrita.";
        _message = "Confira o caminho final e confirme a cópia.";
    }

    public async Task ConfirmCopyAsync(bool requireConfirmation = true)
    {
        if (_isBusy) return;
        try
        {
            var plan = _copyPlan ?? throw new IOException("Prepare uma prévia da cópia antes de confirmar.");
            if (requireConfirmation && !_desktop.Confirm("Confirmar cópia", _preview + "\n\nCopiar este documento?"))
            { _message = "Cópia cancelada. Nenhuma alteração realizada."; return; }
            _isBusy = true;
            _message = "Copiando e verificando integridade. Aguarde antes de fechar.";
            NotifyAll();
            var result = await Task.Run(() => _copy.Copy(plan));
            _message = $"Cópia verificada: {result.Destination}\n{result.Bytes} bytes · SHA-256 {result.Sha256}\nOriginal preservado.";
            Invalidate();
        }
        catch (Exception ex) when (Expected(ex)) { _message = ex.Message; }
        finally { _isBusy = false; UpdateLiveCopy(); NotifyAll(); }
    }

    private void Invalidate()
    {
        _directoryPlan = null;
        _copyPlan = null;
        _preview = "Nenhuma operação preparada. Atualize a prévia após editar os dados.";
    }

    private bool Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        Invalidate();
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Preview)));
        OnOperationalInputChanged(name);
        return true;
    }

    private static void Replace<T>(ObservableCollection<T> collection, IEnumerable<T> values)
    {
        collection.Clear();
        foreach (var value in values) collection.Add(value);
    }

    private static bool Expected(Exception ex) => ex is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException
        or NotSupportedException or SecurityException or System.ComponentModel.Win32Exception;
    private void NotifyAll() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null));
}
