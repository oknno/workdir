using System.IO;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Workdir.Models;
using Workdir.Services;
using Workdir.ViewModels;
using Workdir.Views;

namespace Workdir.Tests;

internal static class TemporalGenerationTests
{
    public static void Run(string root, Action<string, Action> test)
    {
        Directory.CreateDirectory(root);
        var service = new DirectoryService();
        string Workspace(string name) => Directory.CreateDirectory(Path.Combine(root, name)).FullName;
        DirectoryTemplate Template(TemporalCreationMode mode) => new("Pessoal", "rotina", ["Entrada", "Saida\\Revisoes"],
            TemporalPattern: "{year}/{month}", DailyDirectory: "Diario", CreationMode: mode);
        var date = new DateTime(2028, 2, 15);
        foreach (var mode in Enum.GetValues<TemporalCreationMode>())
            test($"S022 Modo {mode}: plano e execução", () =>
            {
                var workspace = Workspace(mode.ToString());
                var plan = service.Preview(workspace, Template(mode), date);
                Check(!Directory.EnumerateFileSystemEntries(workspace).Any());
                Check(plan.Entries!.All(entry => !entry.Exists));
                var result = service.Create(plan);
                Check(result.Succeeded && result.Created.Length == plan.RelativeDirectories.Length && result.Preserved.Length == 0);
                var period = Path.Combine(workspace, "rotina", "2028", "02");
                if (mode == TemporalCreationMode.MONTHLY)
                {
                    Check(Directory.Exists(Path.Combine(period, "Entrada")) && !Directory.Exists(Path.Combine(period, "Diario")));
                }
                else
                {
                    Check(!Directory.Exists(Path.Combine(period, "Entrada")));
                    var days = Directory.GetDirectories(Path.Combine(period, "Diario"));
                    Check(days.Length == (mode == TemporalCreationMode.DAILY_ON_DEMAND ? 1 : 29));
                    Check(Directory.GetFileSystemEntries(Path.Combine(period, "Diario", "2028-02-15")).Length == 0);
                }
                Check(!Directory.EnumerateFiles(workspace, "*", SearchOption.AllDirectories).Any());
                var again = service.Create(plan);
                Check(again.Created.Length == 0 && again.Preserved.Length == plan.RelativeDirectories.Length);
                Check(again.Feedback == "[OK] Estrutura já existente. Nenhuma alteração necessária.");
            });

        foreach (var calendar in new[] { (2027, 2, 28), (2028, 2, 29), (2028, 4, 30), (2028, 1, 31), (2000, 2, 29), (2100, 2, 28) })
            test($"S022 Calendário completo {calendar.Item1}-{calendar.Item2:00}", () =>
            {
                var workspace = Workspace($"calendar-{calendar.Item1}-{calendar.Item2}");
                var plan = service.Preview(workspace, Template(TemporalCreationMode.DAILY_FULL_MONTH), new DateTime(calendar.Item1, calendar.Item2, 17));
                service.Create(plan);
                var daily = Path.Combine(workspace, "rotina", calendar.Item1.ToString(), calendar.Item2.ToString("00"), "Diario");
                var actual = Directory.GetDirectories(daily).Select(Path.GetFileName).Order().ToArray();
                var expected = Enumerable.Range(1, calendar.Item3).Select(day => $"{calendar.Item1}-{calendar.Item2:00}-{day:00}").ToArray();
                Check(actual.SequenceEqual(expected)); // All dates, including weekends; no holiday provider is used.
            });
        test("S022 Mês completo sem subpasta diária e padrão com data", () =>
        {
            var workspace = Workspace("full-no-subfolder");
            var template = Template(TemporalCreationMode.DAILY_FULL_MONTH) with { DailyDirectory = "", TemporalPattern = "{date}" };
            var plan = service.Preview(workspace, template, date);
            Check(plan.RelativeDirectories.Contains("rotina\\2028-02-29\\2028-02-29"));
            service.Create(plan);
            Check(Directory.GetDirectories(Path.Combine(workspace, "rotina")).Length == 29);
        });

        test("S022 JSON legado não é alterado nem recebe modo implícito", () =>
        {
            var path = Path.Combine(root, "legacy.json");
            var json = "[{\"Name\":\"Legado\",\"Destination\":\"base\",\"Subdirectories\":[\"Entrada\"],\"Monthly\":true}]";
            File.WriteAllText(path, json);
            var templates = new TemplateService(path);
            var legacy = templates.Load().Single();
            Check(legacy.CreationMode is null && File.ReadAllText(path) == json);
            var workspace = Workspace("legacy");
            Check(service.Preview(workspace, legacy, date, false).TargetDirectory == "base\\2028-02");
            Check(service.Preview(workspace, legacy, date, true).TargetDirectory == "base\\2028-02\\2028-02-15");
            Reject(() => service.Preview(workspace, legacy, date));
            Check(File.ReadAllText(path) == json);
        });
        test("S022 Modos persistidos como nomes JSON e desconhecidos rejeitados", () =>
        {
            var path = Path.Combine(root, "modes.json");
            var templates = new TemplateService(path);
            foreach (var mode in Enum.GetValues<TemporalCreationMode>()) templates.Save(Template(mode) with { Name = mode.ToString() });
            Check(templates.Load().Select(t => t.CreationMode!.Value).SequenceEqual(Enum.GetValues<TemporalCreationMode>()));
            var json = File.ReadAllText(path);
            Check(json.Contains("\"CreationMode\": \"DAILY_FULL_MONTH\""));
            File.WriteAllText(path, json.Replace("DAILY_FULL_MONTH", "UNKNOWN"));
            Reject(() => templates.Load());
            Reject(() => TemplateService.Validate(Template((TemporalCreationMode)99)));
        });

        test("S022 Contagem efetiva, mistura de criados/preservados e prévia existente", () =>
        {
            var workspace = Workspace("counts");
            var template = new DirectoryTemplate("a", "base", ["Entrada"], Monthly: false, CreationMode: TemporalCreationMode.MONTHLY);
            var plan = service.Preview(workspace, template, date);
            Directory.CreateDirectory(Path.Combine(workspace, "base")); // Changed after preview.
            var result = service.Create(plan);
            Check(result.Created.SequenceEqual(new[] { "base\\Entrada" }) && result.Preserved.SequenceEqual(new[] { "base" }));
            Check(result.Feedback == "[OK] 1 criados / 1 preservados.");
            var existing = service.Preview(workspace, template, date);
            Check(existing.Entries!.All(entry => entry.Exists));
            var duplicate = service.Create(new DirectoryPlan(workspace, ["base\\Entrada", "base", "base\\Entrada"]));
            Check(duplicate.Created.Length == 0 && duplicate.Preserved.Length == 2);
            var fresh = service.Create(new DirectoryPlan(workspace, ["outro", "outro\\filho"]));
            Check(fresh.Feedback == "[OK] 2 diretórios criados.");
        });
        test("S022 Arquivo conflitante não é substituído", () =>
        {
            var workspace = Workspace("collision");
            var plan = service.Preview(workspace, Template(TemporalCreationMode.DAILY_FULL_MONTH), date);
            var conflicting = Path.Combine(workspace, "rotina");
            File.WriteAllText(conflicting, "preservar");
            var result = Failure(() => service.Create(plan));
            Check(result.Created.Length == 0 && !result.Succeeded && result.Feedback.StartsWith("[ERROR] Falha na criação."));
            Check(result.FailedPath == "rotina" && File.ReadAllText(conflicting) == "preservar");
        });
        test("S022 Falha parcial informa criação efetiva e preserva histórico", () =>
        {
            var workspace = Workspace("partial");
            var denied = Directory.CreateDirectory(Path.Combine(workspace, "negado"));
            var original = denied.GetAccessControl();
            var restricted = denied.GetAccessControl();
            restricted.AddAccessRule(new FileSystemAccessRule(WindowsIdentity.GetCurrent().User!, FileSystemRights.CreateDirectories, AccessControlType.Deny));
            var document = Path.Combine(denied.FullName, "historico.txt");
            File.WriteAllText(document, "histórico fictício");
            denied.SetAccessControl(restricted);
            try
            {
                var result = Failure(() => service.Create(new DirectoryPlan(workspace, ["primeiro", "negado\\filho", "nao-executado"])));
                Check(result.Created.SequenceEqual(new[] { "primeiro" }) && result.Preserved.SequenceEqual(new[] { "negado" }));
                Check(result.FailedPath == "negado\\filho" && result.Feedback.Contains("Criados:\nprimeiro") && result.Error is not null);
                Check(Directory.Exists(Path.Combine(workspace, "primeiro")) && !Directory.Exists(Path.Combine(workspace, "nao-executado")));
                Check(File.ReadAllText(document) == "histórico fictício");
            }
            finally { denied.SetAccessControl(original); }
        });
        test("S022 Limites preservados nos três modos e planos forjados", () =>
        {
            var workspace = Workspace("boundaries");
            foreach (var mode in Enum.GetValues<TemporalCreationMode>())
            {
                Reject(() => service.Preview(workspace, Template(mode) with { Destination = "..\\fora" }, date));
                Reject(() => service.Preview(workspace, Template(mode) with { DailyDirectory = "..\\fora" }, date));
            }
            Reject(() => service.Create(new DirectoryPlan(workspace, ["..\\fora"])));
            Check(!Directory.EnumerateFileSystemEntries(workspace).Any());
        });

        var uiWorkspace = Workspace("ui");
        var uiTemplates = new TemplateService(Path.Combine(root, "ui-templates.json"));
        foreach (var mode in Enum.GetValues<TemporalCreationMode>()) uiTemplates.Save(Template(mode) with { Name = mode.ToString() });
        uiTemplates.Save(Template(TemporalCreationMode.MONTHLY) with { Name = "Legado", CreationMode = null });
        var desktop = new FakeDesktop();
        var vm = new OrganizationViewModel(uiTemplates, new OrganizationOptionsService(Path.Combine(root, "ui-options.json")), desktop);
        vm.SetWorkspace(uiWorkspace);
        test("S022 UI seleciona modo, campos mínimos e prévia relativa", () =>
        {
            foreach (var mode in Enum.GetValues<TemporalCreationMode>())
            {
                vm.SelectedTemplate = vm.Templates.Single(t => t.CreationMode == mode);
                vm.ContextDate = "2028-02-15";
                vm.ContextMonth = "2028-02";
                vm.PreviewStructureCommand.Execute(null);
                Check(vm.NeedsCreationDate == (mode == TemporalCreationMode.DAILY_ON_DEMAND));
                Check(vm.NeedsCreationMonth != vm.NeedsCreationDate);
                Check(vm.Preview.Contains("[CRIAR]") && !vm.Preview.Contains(uiWorkspace));
            }
        });
        test("S022 Confirmação explícita e feedback inline sem pop-up de resultado", () =>
        {
            vm.SelectedTemplate = vm.Templates.Single(t => t.CreationMode == TemporalCreationMode.MONTHLY);
            vm.PreviewStructureCommand.Execute(null);
            desktop.Accept = false;
            vm.CreateDirectoriesCommand.Execute(null);
            Check(!Directory.GetDirectories(uiWorkspace).Any());
            desktop.Accept = true;
            vm.CreateDirectoriesCommand.Execute(null);
            Check(vm.Message.StartsWith("[OK]") && desktop.Confirmations == 2);
            Check(!desktop.LastConfirmation.Contains(uiWorkspace));
            vm.PreviewStructureCommand.Execute(null);
            Check(vm.Preview.Contains("[EXISTE]") && !vm.Preview.Contains("[CRIAR]"));
            vm.CreateDirectoriesCommand.Execute(null);
            Check(vm.Message == "[OK] Estrutura já existente. Nenhuma alteração necessária.");
        });
        test("S022 UI de legado preserva escolha sem regravar configuração", () =>
        {
            var before = File.ReadAllText(Path.Combine(root, "ui-templates.json"));
            vm.SelectedTemplate = vm.Templates.Single(t => t.Name == "Legado");
            Check(vm.IsLegacyTemplate && vm.EffectiveCreationMode == TemporalCreationMode.DAILY_ON_DEMAND);
            vm.LegacyMode = vm.LegacyModes.First();
            vm.PreviewStructureCommand.Execute(null);
            Check(vm.NeedsCreationMonth && vm.Preview.Contains("Entrada"));
            Check(File.ReadAllText(Path.Combine(root, "ui-templates.json")) == before);
        });
        test("S022 Smoke WPF dos três modos e seletor do template", () =>
        {
            var settings = new SettingsService(Path.Combine(root, "ui-settings.json"));
            Check(settings.Save(uiWorkspace).IsReady);
            var window = new MainWindow(new MainViewModel(settings, new FakePicker(), vm));
            try
            {
                window.Show();
                window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
                var view = Find<OrganizationView>(window)!;
                foreach (var mode in Enum.GetValues<TemporalCreationMode>())
                {
                    vm.SelectedTemplate = vm.Templates.Single(t => t.CreationMode == mode);
                    vm.ShowStructureCommand.Execute(null);
                    window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
                    Check(((FrameworkElement)view.FindName("CreationDateFields")).Visibility == (mode == TemporalCreationMode.DAILY_ON_DEMAND ? Visibility.Visible : Visibility.Collapsed));
                    Check(((FrameworkElement)view.FindName("CreationMonthFields")).Visibility == (mode == TemporalCreationMode.DAILY_ON_DEMAND ? Visibility.Collapsed : Visibility.Visible));
                    Check(((ListBox)view.FindName("LegacyModeSelector")).Visibility == Visibility.Collapsed);
                    Check(((Button)view.FindName("PreviewStructureButton")).Command == vm.PreviewStructureCommand);
                    Screenshot(window, $"sprint-02-2-{mode}.png");
                }
                vm.SelectedSection = 1;
                window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
                Check(((ListBox)view.FindName("CreationModeSelector")).Items.Count == 4);
            }
            finally { window.Close(); }
        });
        test("S022 Falha parcial aparece na interface sem confirmação adicional", () =>
        {
            var workspace = Workspace("ui-partial");
            var templates = new TemplateService(Path.Combine(root, "partial-templates.json"));
            templates.Save(new DirectoryTemplate("Parcial", "base", ["primeiro", "negado\\filho"],
                Monthly: false, CreationMode: TemporalCreationMode.MONTHLY));
            var denied = Directory.CreateDirectory(Path.Combine(workspace, "base", "negado"));
            var original = denied.GetAccessControl();
            var restricted = denied.GetAccessControl();
            restricted.AddAccessRule(new FileSystemAccessRule(WindowsIdentity.GetCurrent().User!, FileSystemRights.CreateDirectories, AccessControlType.Deny));
            denied.SetAccessControl(restricted);
            try
            {
                var adapter = new FakeDesktop();
                var model = new OrganizationViewModel(templates,
                    new OrganizationOptionsService(Path.Combine(root, "partial-options.json")), adapter);
                model.SetWorkspace(workspace);
                model.SelectedTemplate = model.Templates.Single();
                model.PreviewStructureCommand.Execute(null);
                model.CreateDirectoriesCommand.Execute(null);
                Check(model.Message.StartsWith("[ERROR] Falha na criação."));
                Check(model.Message.Contains("1 criados / 2 preservados") && model.Message.Contains("base\\primeiro"));
                Check(model.Message.Contains("base\\negado\\filho") && adapter.Confirmations == 1);
                Check(Directory.Exists(Path.Combine(workspace, "base", "primeiro")));
            }
            finally { denied.SetAccessControl(original); }
        });
    }

    private static DirectoryCreationResult Failure(Action action)
    {
        try { action(); }
        catch (DirectoryCreationException ex) { return ex.Result; }
        throw new Exception("Esperada falha de criação.");
    }
    private static void Reject(Action action)
    {
        try { action(); }
        catch (Exception ex) when (ex is IOException or InvalidDataException or ArgumentException) { return; }
        throw new Exception("Entrada inválida deveria ser rejeitada.");
    }
    private static void Check(bool condition) { if (!condition) throw new Exception("Condição esperada não atendida."); }
    private static T? Find<T>(DependencyObject parent) where T : DependencyObject
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is T value) return value;
            if (Find<T>(child) is { } found) return found;
        }
        return null;
    }
    private static void Screenshot(MainWindow window, string name)
    {
        var directory = Path.Combine(Environment.CurrentDirectory, "artifacts");
        Directory.CreateDirectory(directory);
        var bitmap = new RenderTargetBitmap((int)window.ActualWidth, (int)window.ActualHeight, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(window);
        var encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var file = File.Create(Path.Combine(directory, name)); encoder.Save(file);
    }
    private sealed class FakeDesktop : IDesktopActions
    {
        public bool Accept { get; set; } = true;
        public int Confirmations { get; private set; }
        public string LastConfirmation { get; private set; } = "";
        public string? PickSource() => null;
        public bool Confirm(string title, string text) { Confirmations++; LastConfirmation = text; return Accept; }
    }
    private sealed class FakePicker : IWorkspacePicker { public string? Pick() => null; }
}
