using System.Diagnostics;
using System.IO;
using System.Windows.Controls;
using System.Windows.Threading;
using Workdir.Models;
using Workdir.Services;
using Workdir.ViewModels;
using Workdir.Views;

namespace Workdir.Tests;

internal static class ProductivityTests
{
    public static void Run(string root, Action<string, Action> test)
    {
        var workspace = Directory.CreateDirectory(Path.Combine(root, "workspace")).FullName;
        var outside = Directory.CreateDirectory(Path.Combine(root, "outside")).FullName;
        var context = Directory.CreateDirectory(Path.Combine(workspace, "contexto")).FullName;
        File.WriteAllText(Path.Combine(context, "analise.md"), "# Registro\n#analise #relatorio #ANALISE\ntexto fictício");
        File.WriteAllText(Path.Combine(context, "analise.pdf"), "Fictício, conteúdo não deve ser lido.");
        File.WriteAllText(Path.Combine(context, "~$oculto.md"), "#analise");
        File.WriteAllText(Path.Combine(outside, "externo.md"), "#analise");
        var search = new SearchService();
        SearchResult Find(SearchQuery query) => search.SearchAsync(workspace, query).GetAwaiter().GetResult();
        var day = new DateTime(2026, 11, 18);
        var daily = new DirectoryTemplate("Diário", "registros", [], TemporalPattern: "{year}/{month}", DailyDirectory: "dias", CreationMode: TemporalCreationMode.DAILY_ON_DEMAND);
        var journal = new JournalService();
        var text = "# 2026-11-18\n\n## Atividades\n\n- Atividade fictícia.\n\n## Observações\n\nTexto.\n\n## Tags\n\n#analise #relatorio\n";
        void Add(string name, Action action) => test("S03 " + name, action);

        Add("Pesquisa por nome parcial, completo e extensão", () =>
        {
            Check(Find(new(Name: "ANALI")).Entries.Length == 2);
            Check(Find(new(Name: "analise.md")).Entries.Single().Name == "analise.md");
            Check(Find(new(Extension: ".PDF")).Entries.Single().Name == "analise.pdf");
        });
        Add("Pesquisa por diretório, datas inclusivas e diretórios", () =>
        {
            Check(Find(new(Directory: "contexto", From: DateTime.Today, Through: DateTime.Today)).Entries.Length == 2);
            Check(Find(new(From: DateTime.Today.AddDays(1))).Entries.Length == 0);
            Check(Find(new(Name: "contexto")).Entries.Single().IsDirectory);
            Throws(() => Find(new(From: day.AddDays(1), Through: day)));
        });
        Add("Tags sem catálogo, Unicode, sem confundir títulos e prefixos", () =>
        {
            Check(MarkdownTags.Parse("# Título\n## Tags\n#análise #ANÁLISE #planejamento #relatorio-extra").Length == 3);
            Check(Find(new(Tags: "#ANALISE #relatorio")).Entries.Single().Name == "analise.md");
            Check(Find(new(Tags: "#ana")).Entries.Length == 0);
            Throws(() => Find(new(Tags: "analise")));
        });
        foreach (var path in new[] { "..", "contexto/../..", outside, "contexto:stream" })
            Add("Pesquisa bloqueia " + path, () => Throws(() => Find(new(Directory: path))));
        Add("Pesquisa cancelada antes da execução", () =>
        {
            using var cancellation = new CancellationTokenSource();
            cancellation.Cancel();
            try { search.SearchAsync(workspace, new(), cancellation.Token).GetAwaiter().GetResult(); throw new Exception("Não cancelou."); }
            catch (OperationCanceledException) { }
        });
        Add("Pesquisa cancelável durante execução e sem resultados obsoletos", () =>
        {
            var vm = CreateVm();
            var task = vm.SearchAsync();
            Check(vm.IsSearching && vm.SearchFeedback.Contains("BUSY"));
            vm.CancelSearchCommand.Execute(null);
            Pump(task);
            Check(!vm.IsSearching && vm.SearchEntries.Count == 0 && vm.SearchFeedback.Contains("CANCELADO"));
        });
        Add("Pesquisa ignora junction e recusa escopo redirecionado", () =>
        {
            var link = Path.Combine(workspace, "link");
            using var process = Process.Start(new ProcessStartInfo("cmd.exe", $"/c mklink /J \"{link}\" \"{outside}\"") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true });
            process!.WaitForExit();
            Check(process.ExitCode == 0);
            try
            {
                Check(Find(new(Name: "externo")).Entries.Length == 0);
                Throws(() => Find(new(Directory: "link")));
                Throws(() => journal.Load(workspace, daily with { Destination = "link" }, day));
            }
            finally { Directory.Delete(link); }
        });
        Add("Pesquisa e diário não leem Markdown offline", () =>
        {
            var offline = Path.Combine(context, "offline.md");
            File.WriteAllText(offline, "#analise");
            File.SetAttributes(offline, File.GetAttributes(offline) | FileAttributes.Offline);
            try
            {
                Check(Find(new(Name: "offline")).Entries.Length == 1);
                Check(Find(new(Name: "offline", Tags: "#analise")).Entries.Length == 0);
                Throws(() => JournalService.ReadLocal(offline));
            }
            finally { File.SetAttributes(offline, FileAttributes.Normal); }
        });
        Add("Markdown grande é ignorado sem impedir metadados", () =>
        {
            var large = Path.Combine(context, "grande.md");
            using (var stream = File.Create(large)) stream.SetLength(JournalService.MaxBytes + 1);
            Check(Find(new(Name: "grande")).Entries.Length == 1);
            Check(Find(new(Name: "grande", Tags: "#analise")).Entries.Length == 0);
        });
        Add("Markdown UTF-8 inválido não interrompe pesquisa por tags", () =>
        {
            File.WriteAllBytes(Path.Combine(context, "invalido.md"), [0xFF, 0xFE, 0xFF]);
            var result = Find(new(Tags: "#analise"));
            Check(result.Entries.Any(e => e.Name == "analise.md") && result.Skipped > 0);
        });
        Add("Consulta e navegação não criam pastas", () =>
        {
            var snapshot = journal.Load(workspace, daily, day);
            Check(snapshot.Revision is null && snapshot.Content == "");
            Check(!Directory.Exists(Path.Combine(workspace, "registros")));
            var vm = CreateVm();
            vm.JournalContext = daily; vm.JournalDate = "2026-11-18";
            vm.LoadJournalCommand.Execute(null); vm.NextDayCommand.Execute(null); vm.PreviousDayCommand.Execute(null);
            Check(vm.JournalDate == "2026-11-18" && !Directory.Exists(Path.Combine(workspace, "registros")));
        });
        Add("MONTHLY bloqueado e dois modos diários usam resolvedor existente", () =>
        {
            Throws(() => journal.Load(workspace, daily with { CreationMode = TemporalCreationMode.MONTHLY }, day));
            foreach (var mode in new TemporalCreationMode?[] { null, TemporalCreationMode.DAILY_ON_DEMAND, TemporalCreationMode.DAILY_FULL_MONTH })
                Check(journal.Load(workspace, daily with { CreationMode = mode }, day).Directory == TemporalPaths.Context(daily, day, true));
        });
        Add("Não grava registro vazio nem cria pasta sem confirmação", () =>
        {
            var snapshot = journal.Load(workspace, daily, day);
            Throws(() => journal.Save(snapshot, "", true));
            Throws(() => journal.Save(snapshot, JournalService.Initial(day), true));
            Throws(() => journal.Save(snapshot, text, false));
            Check(!Directory.Exists(Path.Combine(workspace, snapshot.Directory)));
        });
        Add("Criação explícita, edição, backup e consulta anterior", () =>
        {
            var first = journal.Save(journal.Load(workspace, daily, day), text, true);
            Check(journal.Load(workspace, daily, day).Content == text);
            var edited = journal.Save(first, text + "\n#planejamento", false);
            Check(edited.Revision != first.Revision);
            var backup = Directory.GetFiles(Path.Combine(workspace, first.Directory), ".workdir-*.previous.md").Single();
            Check(File.ReadAllText(backup) == text);
            Check(journal.Load(workspace, daily, day.AddDays(-1)).Revision is null);
            Check(journal.Load(workspace, daily, day).Content.EndsWith("#planejamento"));
        });
        Add("Conflito externo preserva versão atual e não publica edição", () =>
        {
            var snapshot = journal.Load(workspace, daily, day);
            var path = Path.Combine(workspace, snapshot.Directory, "resumo.md");
            File.WriteAllText(path, "Alteração externa fictícia.");
            Throws(() => journal.Save(snapshot, text, false));
            Check(File.ReadAllText(path) == "Alteração externa fictícia.");
        });
        Add("Conflito de criação e exclusão externa", () =>
        {
            var snapshot = journal.Load(workspace, daily, day.AddDays(1));
            var current = journal.Save(snapshot, text, true);
            Throws(() => journal.Save(snapshot, "Outra edição", false));
            var path = Path.Combine(workspace, snapshot.Directory, "resumo.md");
            File.Delete(path);
            Throws(() => journal.Save(current, text, false));
            Check(!File.Exists(path));
        });
        Add("Falha com arquivo bloqueado preserva bytes anteriores", () =>
        {
            var snapshot = journal.Load(workspace, daily, day);
            var path = Path.Combine(workspace, snapshot.Directory, "resumo.md");
            var before = File.ReadAllBytes(path);
            using (var locked = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None)) Throws(() => journal.Save(snapshot, text, false));
            Check(File.ReadAllBytes(path).SequenceEqual(before));
        });
        Add("Falha de publicação preserva resumo e parcial para recuperação", () =>
        {
            var snapshot = journal.Load(workspace, daily, day);
            var directory = Path.Combine(workspace, snapshot.Directory);
            var path = Path.Combine(directory, "resumo.md");
            var before = File.ReadAllBytes(path);
            File.SetAttributes(path, FileAttributes.ReadOnly);
            try
            {
                Throws(() => journal.Save(snapshot, text, false));
                Check(File.ReadAllBytes(path).SequenceEqual(before));
                Check(Directory.GetFiles(directory, ".workdir-*.partial").Length > 0);
            }
            finally { File.SetAttributes(path, FileAttributes.Normal); }
        });
        Add("Conflito no editor mantém texto até recarga autorizada", () =>
        {
            var desktop = new FakeDesktop();
            var vm = CreateVm(desktop);
            vm.JournalContext = daily; vm.JournalDate = "2026-11-18";
            vm.LoadJournalCommand.Execute(null);
            vm.JournalText = text;
            var path = Path.Combine(workspace, JournalService.DayDirectory(daily, day), "resumo.md");
            File.WriteAllText(path, "Versão externa para conflito do editor.");
            vm.SaveJournalCommand.Execute(null);
            Check(vm.Message.Contains("Conflito") && vm.JournalDirty && vm.JournalText == text);
            vm.LoadJournalCommand.Execute(null); Check(vm.JournalText == text);
            desktop.Allow = true; vm.LoadJournalCommand.Execute(null);
            Check(!vm.JournalDirty && vm.JournalText == "Versão externa para conflito do editor.");
            File.WriteAllText(path, "Alteração externa fictícia.");
        });
        Add("Recarga e troca de workspace não descartam edição sem autorização", () =>
        {
            var vm = CreateVm();
            var settings = new SettingsService(Path.Combine(root, "guard-settings.json"));
            Check(settings.Save(workspace).IsReady);
            var main = new MainViewModel(settings, new FakePicker(), vm);
            vm.JournalContext = daily; vm.JournalDate = "2026-11-18";
            vm.LoadJournalCommand.Execute(null); vm.JournalText = text;
            main.ReloadCommand.Execute(null); main.SelectWorkspaceCommand.Execute(null);
            Check(vm.JournalDirty && vm.JournalText == text && !vm.CanLeaveProductivity());
        });
        Add("Troca de workspace cancela pesquisa e limpa resultados anteriores", () =>
        {
            var vm = CreateVm();
            var task = vm.SearchAsync();
            vm.SetWorkspace(outside);
            Pump(task);
            Check(vm.SearchEntries.Count == 0 && vm.SearchFeedback.Contains("CANCELADO"));
        });
        Add("UI confirma pasta, mantém edição após cancelar e bloqueia destino divergente", () =>
        {
            var desktop = new FakeDesktop();
            var vm = CreateVm(desktop);
            vm.JournalContext = daily; vm.JournalDate = "2026-12-03";
            vm.NewJournalCommand.Execute(null); vm.JournalText = text;
            vm.SaveJournalCommand.Execute(null);
            Check(desktop.Confirmations == 1 && vm.JournalDirty);
            Check(!Directory.Exists(Path.Combine(workspace, JournalService.DayDirectory(daily, new(2026, 12, 3)))));
            vm.NextDayCommand.Execute(null); Check(vm.JournalDate == "2026-12-03");
            vm.NewJournalCommand.Execute(null); Check(vm.JournalText == text);
            vm.JournalDate = "2026-12-04";
            vm.SaveJournalCommand.Execute(null); Check(vm.Message.Contains("Consulte") && vm.JournalDirty);
            vm.JournalDate = "2026-12-03";
            desktop.Allow = true; vm.SaveJournalCommand.Execute(null);
            Check(!vm.JournalDirty && vm.JournalEntries.Any(e => e.Name == "resumo.md"));
        });
        foreach (var command in new[] { "hoje", "explorar", "templates", "temp", "buscar análise fiscal", "diario", "dia 2028-02-29", "ajuda", " HOJE " })
            Add("Comando reconhecido: " + command, () => Check(InternalCommand.Parse(command).Name.Length > 0));
        foreach (var command in new[] { "", "powershell", "hoje extra", "buscar", "dia 2026-02-29", "dia 18/11/2026", "cmd /c dir", "ajuda; explorar" })
            Add("Comando inválido: " + command, () => Throws(() => InternalCommand.Parse(command)));
        Add("Comandos navegam, pesquisam e informam erros", () =>
        {
            var vm = CreateVm();
            foreach (var (command, section) in new[] { ("hoje", 0), ("templates", 1), ("explorar", 2), ("temp", 3), ("diario", 6) })
            { vm.CommandText = command; vm.ExecuteInternalCommand.Execute(null); Check(vm.SelectedSection == section); }
            vm.CommandText = "buscar analise"; vm.ExecuteInternalCommand.Execute(null);
            while (vm.IsSearching) Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
            Check(vm.SelectedSection == 5 && vm.SearchName == "analise" && vm.SearchEntries.Count == 2);
            vm.CommandText = "incorreto"; vm.ExecuteInternalCommand.Execute(null); Check(vm.Message.Contains("inválido"));
            vm.CommandText = "ajuda"; vm.ExecuteInternalCommand.Execute(null); Check(vm.Message.Contains("buscar <termo>"));
            vm.JournalContext = daily; vm.CommandText = "dia 2026-11-18"; vm.ExecuteInternalCommand.Execute(null);
            Check(vm.SelectedSection == 6 && vm.JournalText == "Alteração externa fictícia.");
        });
        Add("Smoke WPF Pesquisa, Diário, editor e barra interna", () =>
        {
            var vm = CreateVm();
            var settings = new SettingsService(Path.Combine(root, "smoke-settings.json"));
            Check(settings.Save(workspace).IsReady);
            var window = new MainWindow(new MainViewModel(settings, new FakePicker(), vm));
            try
            {
                window.Show();
                window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
                var view = FindView(window)!;
                var tabs = (TabControl)view.FindName("NavigationTabs");
                Check(tabs.Items.Count == 7);
                vm.SelectedSection = 5;
                Pump(vm.SearchAsync());
                Check(vm.SearchFeedback.StartsWith("[OK]") && vm.SearchEntries.Count > 0);
                Check(((Button)view.FindName("SearchButton")).Command == vm.SearchCommand);
                vm.JournalContext = vm.Templates.Single(); vm.JournalDate = "2026-12-03";
                vm.LoadJournalCommand.Execute(null); vm.SelectedSection = 6;
                window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
                Check(((TextBox)view.FindName("JournalEditor")).Text == vm.JournalText);
                Check(((Button)view.FindName("SaveJournalButton")).Command == vm.SaveJournalCommand);
                var artifacts = Path.Combine(Environment.CurrentDirectory, "artifacts");
                Directory.CreateDirectory(artifacts);
                foreach (var section in new[] { 5, 6 })
                {
                    vm.SelectedSection = section;
                    window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
                    var bitmap = new System.Windows.Media.Imaging.RenderTargetBitmap((int)window.ActualWidth, (int)window.ActualHeight, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
                    bitmap.Render(window);
                    var encoder = new System.Windows.Media.Imaging.PngBitmapEncoder();
                    encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));
                    using var file = File.Create(Path.Combine(artifacts, $"sprint-03-tab-{section}.png")); encoder.Save(file);
                }
            }
            finally { window.Close(); }
        });

        OrganizationViewModel CreateVm(FakeDesktop? desktop = null)
        {
            var config = Path.Combine(root, Guid.NewGuid().ToString("N"));
            var templates = new TemplateService(Path.Combine(config, "templates.json"));
            templates.Save(daily);
            var vm = new OrganizationViewModel(templates, new OrganizationOptionsService(Path.Combine(config, "organization.json")), desktop ?? new FakeDesktop());
            vm.SetWorkspace(workspace);
            return vm;
        }
    }

    private static void Pump(Task task)
    {
        var deadline = DateTime.UtcNow.AddSeconds(30);
        while (!task.IsCompleted && DateTime.UtcNow < deadline)
            Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
        Check(task.IsCompleted); task.GetAwaiter().GetResult();
    }
    private static OrganizationView? FindView(System.Windows.DependencyObject parent)
    {
        for (var i = 0; i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = System.Windows.Media.VisualTreeHelper.GetChild(parent, i);
            if (child is OrganizationView view) return view;
            if (FindView(child) is { } nested) return nested;
        }
        return null;
    }
    private static void Check(bool condition) { if (!condition) throw new InvalidOperationException("Condição esperada não atendida."); }
    private static void Throws(Action action)
    {
        try { action(); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException) { return; }
        throw new InvalidOperationException("Operação deveria ser rejeitada.");
    }
    private sealed class FakeDesktop : IDesktopActions
    {
        public bool Allow { get; set; }
        public int Confirmations { get; private set; }
        public string? PickSource() => null;
        public bool Confirm(string title, string text) { Confirmations++; return Allow; }
    }
    private sealed class FakePicker : IWorkspacePicker { public string? Pick() => null; }
}
