using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Workdir.Models;
using Workdir.Services;
using Workdir.ViewModels;
using Workdir.Views;

namespace Workdir.Tests;

internal static class Sprint021Tests
{
    public static void Run(string root, Action<string, Action> test)
    {
        var workspace = Directory.CreateDirectory(Path.Combine(root, "workspace")).FullName;
        var outside = Directory.CreateDirectory(Path.Combine(root, "outside")).FullName;
        Directory.CreateDirectory(Path.Combine(workspace, "destino"));
        Directory.CreateDirectory(Path.Combine(workspace, "temporario"));
        var source = Path.Combine(outside, "origem.txt");
        File.WriteAllText(source, "conteúdo fictício da Sprint 02.1");
        var templatesPath = Path.Combine(root, "templates.json");
        var templates = new TemplateService(templatesPath);
        var options = new OrganizationOptionsService(Path.Combine(root, "organization.json"));
        var directories = new DirectoryService();
        var date = new DateTime(2028, 3, 17);
        test("S021 JSON legado mantém caminhos físicos", () =>
        {
            File.WriteAllText(templatesPath, "[{\"Name\":\"Legado\",\"Destination\":\"legado\",\"Subdirectories\":[\"Entrada\"],\"Monthly\":true}]");
            var legacy = templates.Load().Single();
            Check(directories.Preview(workspace, legacy, date, false).TargetDirectory == "legado\\2028-03");
            Check(directories.Preview(workspace, legacy, date, true).TargetDirectory == "legado\\2028-03\\2028-03-17");
            Check(directories.Preview(workspace, legacy with { Monthly = false }, date, true).TargetDirectory == "legado\\2028-03-17");
        });
        test("S021 Tokens, idiomas e subpasta diária persistidos", () =>
        {
            var template = new DirectoryTemplate("Pessoal", "rotina", [], TemporalPattern: "{year}/Fechamento-{month_name}", DailyDirectory: "Diario");
            Check(directories.Preview(workspace, template, date, true).TargetDirectory == "rotina\\2028\\Fechamento-março\\Diario\\2028-03-17");
            Check(directories.Preview(workspace, template with { MonthCulture = "en-US" }, date, false).TargetDirectory == "rotina\\2028\\Fechamento-March");
            Check(TemporalPaths.Expand("{year}/{month}", date, "pt-BR") == "2028\\03");
            Check(TemporalPaths.Expand("{year}/{year}-{month}", date, "pt-BR") == "2028\\2028-03");
            Check(TemporalPaths.Expand("{date}", date, "pt-BR") == "2028-03-17");
            templates.Save(template);
            var loaded = templates.Load().Single(t => t.Name == "Pessoal");
            Check(loaded.TemporalPattern == template.TemporalPattern && loaded.DailyDirectory == "Diario" && loaded.MonthCulture == "pt-BR");
        });
        foreach (var pattern in new[] { "../fora", "{unknown}", "C:/fora", "{year}/../fora", "{year}/CON" })
            test("S021 Padrão temporal rejeitado: " + pattern, () => Reject(() => TemporalPaths.Expand(pattern, date, "pt-BR")));
        test("S021 Subpasta diária inválida não escreve", () =>
        {
            Reject(() => directories.Preview(workspace, new DirectoryTemplate("a", "ausente", [], DailyDirectory: "../fora"), date, true));
            Check(!Directory.Exists(Path.Combine(workspace, "ausente")));
        });
        test("S021 Alterar padrão não migra pastas", () =>
        {
            var old = new DirectoryTemplate("Contexto", "existente", []);
            directories.Create(directories.Preview(workspace, old, date, false));
            _ = directories.Preview(workspace, old with { TemporalPattern = "{year}/{month}" }, date, false);
            Check(Directory.Exists(Path.Combine(workspace, "existente", "2028-03")));
            Check(!Directory.Exists(Path.Combine(workspace, "existente", "2028", "03")));
        });
        test("S021 Cloud Files difere de links e reparse desconhecido", () =>
        {
            var attr = FileAttributes.ReparsePoint;
            Check(WorkspaceBoundary.Classify(FileAttributes.Normal, 0) == ReparseKind.Local);
            Check(WorkspaceBoundary.Classify(attr, 0x9000001A) == ReparseKind.Cloud);
            Check(WorkspaceBoundary.Classify(attr, 0x9000301A) == ReparseKind.Cloud);
            Check(WorkspaceBoundary.Classify(attr, 0xA0000003) == ReparseKind.Junction);
            Check(WorkspaceBoundary.Classify(attr, 0xA000000C) == ReparseKind.SymbolicLink);
            Check(WorkspaceBoundary.Classify(attr, 0x900000FF) == ReparseKind.Unknown);
            Check(new PathMetadata(attr, 0x900000FF, ReparseKind.Unknown).IsUnsafe);
            Check(new PathMetadata(attr | FileAttributes.Offline, 0x9000001A, ReparseKind.Cloud).IsOnlineOnly);
        });
        test("S021 Autorização online não libera Offline sem tag Cloud", () =>
        {
            var offline = Path.Combine(outside, "offline.txt");
            File.WriteAllText(offline, "fictício");
            File.SetAttributes(offline, FileAttributes.Offline);
            try { Reject(() => new CopyService().Preview(workspace, offline, "destino", "online.txt", true)); }
            finally { File.SetAttributes(offline, FileAttributes.Normal); }
        });
        test("S021 Locks do Office ocultos e preservados", () =>
        {
            var lockFile = Path.Combine(workspace, "temporario", "~$entrada.docx");
            File.WriteAllText(lockFile, "bloqueio fictício");
            File.WriteAllText(Path.Combine(workspace, "temporario", "entrada.txt"), "fictício");
            var entries = new ExplorerService().List(workspace, "temporario");
            Check(entries.Length == 1 && entries[0].Name == "entrada.txt" && File.Exists(lockFile));
        });
        test("S021 Tamanhos em B KB MB GB", () =>
        {
            var e = new WorkspaceEntry("x", "x", "arquivo", 12, DateTime.Now, false, false);
            Check(e.DisplaySize == "12 B" && (e with { Size = 2048 }).DisplaySize == "2 KB");
            Check((e with { Size = 3 * 1024L * 1024 }).DisplaySize == "3 MB");
            Check((e with { Size = 4 * 1024L * 1024 * 1024 }).DisplaySize == "4 GB");
        });
        var desktop = new FakeDesktop { Source = source };
        var vm = new OrganizationViewModel(templates, options, desktop);
        vm.SetWorkspace(workspace);
        test("S021 Hoje compacto e pastas existentes", () =>
        {
            Check(!vm.ShowSaving && !vm.ShowStructure);
            vm.SelectedTemplate = vm.Templates.First(t => t.Name == "Legado");
            var today = directories.Preview(workspace, vm.SelectedTemplate!, DateTime.Today, true);
            directories.Create(today);
            vm.SelectedSection = 1; vm.SelectedSection = 0;
            Check(vm.RelevantDirectories.Contains(today.TargetDirectory!));
            vm.ShowStructureCommand.Execute(null);
            Check(vm.ShowStructure && !vm.ShowSaving && vm.Preview.Contains(today.TargetDirectory!));
            vm.CloseFormCommand.Execute(null);
        });
        test("S021 Nome e prévia automáticos não gravam", () =>
        {
            vm.AddFileCommand.Execute(null); vm.Subject = "ação"; vm.ContextDate = "2028-03-17";
            vm.Destination = "destino"; vm.Description = "";
            Check(vm.ShowSaving && vm.FileName == "2028-03-17_ACAO.txt" && vm.CanSave);
            vm.Description = "revisão";
            Check(vm.FileName == "2028-03-17_ACAO_REVISAO.txt" && vm.LiveCopyPreview.Contains(vm.FileName));
            Check(!Directory.EnumerateFiles(Path.Combine(workspace, "destino")).Any());
        });
        test("S021 Nome manual preservado até autorização de restauração", () =>
        {
            vm.FileName = "meu-nome.txt"; vm.ContextDate = "2028-03-18"; vm.Description = "outra";
            Check(vm.FileName == "meu-nome.txt" && vm.NameWasEdited && vm.CanSave);
            vm.ResetSuggestedNameCommand.Execute(null);
            Check(vm.FileName == "2028-03-18_ACAO_OUTRA.txt" && !vm.NameWasEdited);
        });
        test("S021 Ação única salva sem segunda confirmação", () =>
        {
            Check(vm.SaveCommand.CanExecute(null));
            vm.SaveAsync().GetAwaiter().GetResult();
            Check(File.ReadAllBytes(Path.Combine(workspace, "destino", vm.FileName)).SequenceEqual(File.ReadAllBytes(source)));
            Check(vm.Message.Contains("SHA-256") && desktop.Confirmations == 0 && !vm.CanSave);
        });
        test("S021 Conflito posterior à prévia revalidado", () =>
        {
            vm.FileName = "conflito.txt"; Check(vm.CanSave);
            var final = Path.Combine(workspace, "destino", "conflito.txt"); File.WriteAllText(final, "anterior");
            vm.SaveAsync().GetAwaiter().GetResult();
            Check(File.ReadAllText(final) == "anterior" && !vm.CanSave && vm.LiveCopyPreview.Contains("_R02"));
        });
        test("S021 Seletores respeitam limites", () =>
        {
            desktop.Directory = Path.Combine(workspace, "destino"); vm.PickCopyDestinationCommand.Execute(null);
            Check(vm.Destination == "destino"); vm.PickTemplateDestinationCommand.Execute(null); Check(vm.TemplateDestination == "destino");
            desktop.Directory = outside; vm.PickCopyDestinationCommand.Execute(null); Check(vm.Destination == "destino");
            desktop.Directory = Path.Combine(workspace, "temporario"); vm.PickTemporaryCommand.Execute(null); vm.SaveOptionsCommand.Execute(null);
            Check(options.Load().TemporaryDirectory == "temporario");
        });
        test("S021 Entrar nas listas atualiza somente diretório atual", () =>
        {
            vm.SelectedSection = 2; Check(vm.Entries.Any(e => e.Name == "destino"));
            vm.SelectedEntry = vm.Entries.Single(e => e.Name == "destino"); vm.OpenEntryCommand.Execute(null); vm.SelectedSection = 0;
            File.WriteAllText(Path.Combine(workspace, "destino", "novo.txt"), "fictício"); vm.SelectedSection = 2;
            Check(vm.CurrentDirectory == "destino" && vm.Entries.Any(e => e.Name == "novo.txt"));
            vm.SelectedSection = 3; Check(vm.TemporaryEntries.Count == 1 && vm.TemporaryEntries[0].Name == "entrada.txt");
        });
        test("S021 Campos inválidos desabilitam Salvar", () =>
        {
            vm.FileName = "../escape.txt"; Check(!vm.CanSave && !vm.SaveCommand.CanExecute(null));
            vm.FileName = "seguro.txt"; vm.Destination = "../fora"; Check(!vm.CanSave);
            vm.Destination = "destino"; vm.ContextDate = "inválida"; Check(!vm.CanSave);
        });
        test("S021 Smoke WPF compacto e salvamento sob demanda", () =>
        {
            var settings = new SettingsService(Path.Combine(root, "settings.json")); Check(settings.Save(workspace).IsReady);
            var window = new MainWindow(new MainViewModel(settings, new FakePicker(), vm));
            try
            {
                vm.SelectedSection = 0; vm.CloseFormCommand.Execute(null); window.Show();
                window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
                SaveScreenshot(window, "sprint-02-1-today.png"); Check(window.IsLoaded && !vm.ShowSaving && !vm.ShowStructure);
                vm.ContextDate = "2028-03-19"; vm.AddFileCommand.Execute(null); vm.Destination = "destino"; vm.FileName = "visual.txt";
                window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
                Check(vm.ShowSaving && vm.CanSave); SaveScreenshot(window, "sprint-02-1-save.png");
                vm.SelectedSection = 2;
                window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
                var list = FindList(window, vm.Entries)!;
                var entry = vm.Entries.First(e => e.IsDirectory);
                list.SelectedItem = entry;
                var row = (ListViewItem)list.ItemContainerGenerator.ContainerFromItem(entry);
                list.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left)
                { RoutedEvent = Control.MouseDoubleClickEvent, Source = row });
                Check(vm.CurrentDirectory == entry.RelativePath);
                vm.SelectedSection = 3;
                window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
                var temporary = FindList(window, vm.TemporaryEntries)!;
                temporary.SelectedIndex = 0;
                var temporaryRow = (ListViewItem)temporary.ItemContainerGenerator.ContainerFromIndex(0);
                temporary.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left)
                { RoutedEvent = Control.MouseDoubleClickEvent, Source = temporaryRow });
                Check(vm.SelectedSection == 0 && vm.Source.EndsWith("entrada.txt") && vm.ShowSaving);
            }
            finally { window.Close(); }
        });
    }
    private static ListView? FindList(DependencyObject parent, object entries)
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(parent); index++)
        {
            var child = VisualTreeHelper.GetChild(parent, index);
            if (child is ListView list && ReferenceEquals(list.ItemsSource, entries)) return list;
            var found = FindList(child, entries);
            if (found is not null) return found;
        }
        return null;
    }
    private static void SaveScreenshot(MainWindow window, string name)
    {
        var directory = Path.Combine(Environment.CurrentDirectory, "artifacts"); Directory.CreateDirectory(directory);
        var bitmap = new RenderTargetBitmap((int)window.ActualWidth, (int)window.ActualHeight, 96, 96, PixelFormats.Pbgra32); bitmap.Render(window);
        var encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var file = File.Create(Path.Combine(directory, name)); encoder.Save(file);
    }
    private static void Check(bool condition) { if (!condition) throw new Exception("Condição esperada não atendida."); }
    private static void Reject(Action action)
    {
        try { action(); } catch (Exception ex) when (ex is IOException or ArgumentException or UnauthorizedAccessException) { return; }
        throw new Exception("Entrada deveria ter sido rejeitada.");
    }
    private sealed class FakeDesktop : IDesktopActions
    {
        public string? Source { get; set; }
        public string? Directory { get; set; }
        public int Confirmations { get; private set; }
        public string? PickSource() => Source;
        public string? PickDirectory(string initialDirectory) => Directory;
        public bool Confirm(string title, string text) { Confirmations++; return true; }
    }
    private sealed class FakePicker : IWorkspacePicker { public string? Pick() => null; }
}
