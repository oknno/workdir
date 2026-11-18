using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Windows.Input;
using Workdir.Models;
using Workdir.Services;

namespace Workdir.ViewModels;

public sealed partial class OrganizationViewModel
{
    private readonly JournalService _journal = new();
    private CancellationTokenSource? _searchCancellation;
    private JournalSnapshot? _journalSnapshot;
    private DirectoryTemplate? _journalContext;
    private string _journalDate = DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    private string _journalText = "", _savedJournalText = "";
    private string _searchName = "", _searchDirectory = "", _searchExtension = "", _searchFrom = "", _searchThrough = "", _searchTags = "";
    private string _commandText = "", _searchFeedback = "Informe os filtros e inicie a pesquisa.";
    private bool _searching;
    private readonly System.Windows.Threading.Dispatcher _dispatcher = System.Windows.Threading.Dispatcher.CurrentDispatcher;

    private void InitializeProductivity()
    {
        SearchCommand = new AsyncRelayCommand(SearchAsync);
        CancelSearchCommand = new RelayCommand(() => _searchCancellation?.Cancel());
        OpenSearchCommand = Command(() => OpenProductivityEntry(SelectedSearchEntry));
        OpenSearchDirectoryCommand = Command(() => OpenContaining(SelectedSearchEntry));
        LoadJournalCommand = Command(() => LoadJournal(true));
        NewJournalCommand = Command(() =>
        {
            if (!CanLeaveProductivity()) return;
            LoadJournal(false);
            if (_journalSnapshot is not null && _journalSnapshot.Revision is null) JournalText = JournalService.Initial(JournalDay());
        });
        SaveJournalCommand = Command(SaveJournal);
        PreviousDayCommand = Command(() => MoveJournalDay(-1));
        NextDayCommand = Command(() => MoveJournalDay(1));
        OpenJournalEntryCommand = Command(() => OpenProductivityEntry(SelectedJournalEntry));
        OpenJournalDirectoryCommand = Command(() => _explorer.Open(Workspace(), _journalSnapshot?.Directory ?? throw new IOException("Consulte um dia primeiro.")));
        QuickJournalCommand = Command(() =>
        {
            SelectedSection = 6;
            if (!CanLeaveProductivity()) return;
            _journalContext = SelectedTemplate;
            _journalDate = CurrentDate;
            LoadJournal(false);
        });
        ExecuteInternalCommand = Command(ExecuteInternal);
    }

    public ObservableCollection<WorkspaceEntry> SearchEntries { get; } = [];
    public ObservableCollection<WorkspaceEntry> JournalEntries { get; } = [];
    public WorkspaceEntry? SelectedSearchEntry { get; set; }
    public WorkspaceEntry? SelectedJournalEntry { get; set; }
    public string SearchName { get => _searchName; set => Set(ref _searchName, value); }
    public string SearchDirectory { get => _searchDirectory; set => Set(ref _searchDirectory, value); }
    public string SearchExtension { get => _searchExtension; set => Set(ref _searchExtension, value); }
    public string SearchFrom { get => _searchFrom; set => Set(ref _searchFrom, value); }
    public string SearchThrough { get => _searchThrough; set => Set(ref _searchThrough, value); }
    public string SearchTags { get => _searchTags; set => Set(ref _searchTags, value); }
    public string SearchFeedback => _searchFeedback;
    public bool IsSearching => _searching;
    public string JournalDate { get => _journalDate; set => Set(ref _journalDate, value); }
    public DirectoryTemplate? JournalContext { get => _journalContext; set => Set(ref _journalContext, value); }
    public string JournalText { get => _journalText; set { Set(ref _journalText, value); NotifyAll(); } }
    public bool JournalDirty => _journalText != _savedJournalText;
    public string JournalLocation => _journalSnapshot is { } snapshot ? Path.Combine(snapshot.Directory, "resumo.md") + (JournalDirty ? " [EDITADO]" : "") : "Consulte um contexto e uma data. Nenhuma pasta será criada ao consultar.";
    public string CommandText { get => _commandText; set => Set(ref _commandText, value); }
    public ICommand SearchCommand { get; private set; } = null!;
    public ICommand CancelSearchCommand { get; private set; } = null!;
    public ICommand OpenSearchCommand { get; private set; } = null!;
    public ICommand OpenSearchDirectoryCommand { get; private set; } = null!;
    public ICommand LoadJournalCommand { get; private set; } = null!;
    public ICommand NewJournalCommand { get; private set; } = null!;
    public ICommand SaveJournalCommand { get; private set; } = null!;
    public ICommand PreviousDayCommand { get; private set; } = null!;
    public ICommand NextDayCommand { get; private set; } = null!;
    public ICommand OpenJournalEntryCommand { get; private set; } = null!;
    public ICommand OpenJournalDirectoryCommand { get; private set; } = null!;
    public ICommand QuickJournalCommand { get; private set; } = null!;
    public ICommand ExecuteInternalCommand { get; private set; } = null!;

    private static DateTime ParseDay(string value) => DateTime.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture,
        DateTimeStyles.None, out var date) ? date : throw new IOException("Data inválida. Use AAAA-MM-DD.");
    private DateTime JournalDay() => ParseDay(JournalDate);
    public bool CanLeaveProductivity() => !JournalDirty || _desktop.Confirm("Edição não salva", "Descartar a edição do diário? O arquivo salvo será preservado.");

    public async Task SearchAsync()
    {
        if (_searching) return;
        var cancellation = new CancellationTokenSource();
        _searchCancellation = cancellation;
        _searching = true;
        SearchEntries.Clear();
        SelectedSearchEntry = null;
        _searchFeedback = "[BUSY] Pesquisando…";
        NotifyAll();
        SearchResult? result = null;
        string feedback;
        try
        {
            var query = new SearchQuery(SearchDirectory.Trim(), SearchName, SearchExtension.Trim(),
                string.IsNullOrWhiteSpace(SearchFrom) ? null : ParseDay(SearchFrom),
                string.IsNullOrWhiteSpace(SearchThrough) ? null : ParseDay(SearchThrough), SearchTags);
            result = await new SearchService().SearchAsync(Workspace(), query, cancellation.Token);
            cancellation.Token.ThrowIfCancellationRequested();
            feedback = $"[OK] {result.Entries.Length} resultados; {result.Skipped} itens/pastas ignorados (acesso, links, nuvem ou limite Markdown)."
                + (result.Truncated ? " Limite de 5000 resultados; refine os filtros." : "");
        }
        catch (OperationCanceledException) { feedback = "[CANCELADO] Pesquisa cancelada."; }
        catch (Exception ex) when (Expected(ex)) { feedback = "[ERROR] " + ex.Message; }
        // Console-hosted WPF smoke tests may have no SynchronizationContext. Publish on the owning dispatcher explicitly.
        await _dispatcher.InvokeAsync(() =>
        {
            if (cancellation.IsCancellationRequested) feedback = "[CANCELADO] Pesquisa cancelada.";
            else if (result is not null && feedback.StartsWith("[OK]", StringComparison.Ordinal)) Replace(SearchEntries, result.Entries);
            _searchFeedback = feedback;
            _searchCancellation = null;
            cancellation.Dispose();
            _searching = false;
            NotifyAll();
        });
    }

    private void LoadJournal(bool confirmDiscard)
    {
        if (confirmDiscard && !CanLeaveProductivity()) return;
        var snapshot = _journal.Load(Workspace(), JournalContext ?? throw new IOException("Selecione um contexto compatível com registros diários."), JournalDay());
        var boundary = new WorkspaceBoundary(Workspace());
        using var lease = boundary.Lock(snapshot.Directory, allowMissing: true);
        var entries = Directory.Exists(boundary.Resolve(snapshot.Directory)) ? _explorer.List(Workspace(), snapshot.Directory) : [];
        _journalSnapshot = snapshot;
        _journalText = _savedJournalText = snapshot.Content;
        Replace(JournalEntries, entries);
        SelectedJournalEntry = null;
        _message = snapshot.Revision is null ? "Nenhum resumo existente. Use Novo registro para começar; salvar é explícito." : "Resumo carregado. Tags são editadas diretamente no Markdown.";
        NotifyAll();
    }

    private void SaveJournal()
    {
        var snapshot = _journalSnapshot ?? throw new IOException("Consulte um contexto e uma data antes de salvar.");
        if (JournalContext is null || snapshot.Directory != JournalService.DayDirectory(JournalContext, JournalDay()))
            throw new IOException("Contexto ou data mudou. Consulte o dia antes de salvar; edição mantida.");
        // Validate meaningful content before asking to create any directory.
        if (JournalText == JournalService.Initial(JournalDay()) || string.IsNullOrWhiteSpace(JournalText))
            throw new IOException("Preencha o registro antes de salvar.");
        var boundary = new WorkspaceBoundary(Workspace());
        using var lease = boundary.Lock(snapshot.Directory, allowMissing: true);
        var missing = !Directory.Exists(boundary.Resolve(snapshot.Directory));
        if (missing && !_desktop.Confirm("Criar pasta diária", $"Criar {snapshot.Directory} e salvar resumo.md?"))
        { _message = "Salvamento cancelado; edição mantida."; return; }
        _journalSnapshot = _journal.Save(snapshot, JournalText, missing);
        _savedJournalText = JournalText;
        Replace(JournalEntries, _explorer.List(Workspace(), snapshot.Directory));
        _message = "[OK] resumo.md salvo. Versões anteriores preservadas em .workdir-*.previous.md.";
    }

    private void MoveJournalDay(int delta)
    {
        if (!CanLeaveProductivity()) return;
        var previous = JournalDate;
        _journalDate = JournalDay().AddDays(delta).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        try { LoadJournal(false); }
        catch { _journalDate = previous; throw; }
    }

    private void OpenProductivityEntry(WorkspaceEntry? entry)
    {
        if (entry is null) throw new IOException("Selecione um item.");
        var boundary = new WorkspaceBoundary(Workspace());
        using var lease = boundary.Lock(entry.RelativePath);
        var metadata = WorkspaceBoundary.Inspect(boundary.Resolve(entry.RelativePath));
        var online = metadata.Kind == ReparseKind.Cloud && metadata.IsOnlineOnly;
        if (online && !_desktop.Confirm("Arquivo online", "O Windows poderá baixar este item para abri-lo. Continuar?")) return;
        _explorer.Open(Workspace(), entry.RelativePath, online);
    }
    private void OpenContaining(WorkspaceEntry? entry)
    {
        if (entry is null) throw new IOException("Selecione um item.");
        _explorer.Open(Workspace(), entry.IsDirectory ? entry.RelativePath : Path.GetDirectoryName(entry.RelativePath) ?? "");
    }

    private void ExecuteInternal()
    {
        var command = InternalCommand.Parse(CommandText);
        switch (command.Name)
        {
            case "hoje": SelectedSection = 0; break;
            case "explorar": SelectedSection = 2; break;
            case "templates": SelectedSection = 1; break;
            case "temp": SelectedSection = 3; break;
            case "buscar":
                SelectedSection = 5;
                SearchName = command.Argument;
                SearchCommand.Execute(null);
                return;
            case "diario": SelectedSection = 6; break;
            case "dia":
                SelectedSection = 6;
                if (!CanLeaveProductivity()) return;
                JournalDate = command.Argument;
                LoadJournal(false);
                return;
            case "ajuda":
                _message = "hoje | explorar | templates | temp | buscar <termo> | diario | dia <AAAA-MM-DD> | ajuda";
                return;
        }
        _message = $"[OK] {command.Name}";
    }

    private void ResetProductivity()
    {
        _searchCancellation?.Cancel();
        SearchEntries.Clear();
        SelectedSearchEntry = null;
        JournalEntries.Clear();
        SelectedJournalEntry = null;
        _journalSnapshot = null;
        _journalText = _savedJournalText = "";
    }
}
