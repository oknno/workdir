using System.Diagnostics;
using System.IO;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Workdir.Models;
using Workdir.Services;
using Workdir.ViewModels;
using Workdir.Views;

namespace Workdir.Tests;

internal static class Sprint02Tests
{
    public static void Run(string root, Action<string, Action> test)
    {
        Directory.CreateDirectory(root);
        var workspace = Directory.CreateDirectory(Path.Combine(root, "workspace")).FullName;
        var outside = Directory.CreateDirectory(Path.Combine(root, "outside")).FullName;
        var config = Path.Combine(root, "config");
        var templatePath = Path.Combine(config, "templates.json");
        var templateService = new TemplateService(templatePath);
        var optionsService = new OrganizationOptionsService(Path.Combine(config, "organization.json"));
        var template = new DirectoryTemplate("Pessoal", "contexto", ["Entrada", "Saida\\Revisoes"]);
        var directories = new DirectoryService();
        var explorer = new ExplorerService();
        var copy = new CopyService();
        var date = new DateTime(2028, 2, 29);
        var source = Path.Combine(outside, "origem.PDF");
        var bytes = new byte[320_017];
        new Random(42).NextBytes(bytes);
        File.WriteAllBytes(source, bytes);
        var hash = SHA256.HashData(bytes);
        var destination = Directory.CreateDirectory(Path.Combine(workspace, "destino")).FullName;

        test("S02 Templates ausentes: vazio, sem gravação", () =>
        {
            Check(templateService.Load().Length == 0 && !Directory.Exists(config));
        });
        test("S02 Persistência e edição de templates", () =>
        {
            templateService.Save(template);
            var loaded = new TemplateService(templatePath).Load().Single();
            Check(loaded.Name == template.Name && loaded.Subdirectories.SequenceEqual(template.Subdirectories));
            templateService.Save(template with { Name = "Revisado", Monthly = false }, template.Name);
            Check(templateService.Load().Single().Name == "Revisado");
            templateService.Save(template, "Revisado");
            Reject(() => templateService.Save(template));
        });
        foreach (var invalid in new[] { "{", "null", "[null]", "[{}]", "[{\"Name\":\"a\",\"Destination\":\"../fora\",\"Subdirectories\":[]}]" })
            test($"S02 Template JSON inválido preservado: {invalid}", () =>
            {
                var path = Path.Combine(config, "invalid-templates.json");
                File.WriteAllText(path, invalid);
                var service = new TemplateService(path);
                Reject(() => service.Load());
                Reject(() => service.Save(template));
                Check(File.ReadAllText(path) == invalid);
            });
        test("S02 Templates rejeitam travessia e subdiretórios inválidos", () =>
        {
            Reject(() => templateService.Save(template with { Destination = "..\\outside" }));
            Reject(() => templateService.Save(template with { Subdirectories = ["NUL"] }));
            Reject(() => templateService.Save(template with { Destination = outside }));
        });
        test("S02 Prévia mensal não escreve; criação é idempotente", () =>
        {
            var plan = directories.Preview(workspace, template, date, false);
            Check(!Directory.Exists(Path.Combine(workspace, "contexto")));
            Check(plan.TargetDirectory == "contexto\\2028-02");
            Check(plan.RelativeDirectories.Contains("contexto") && plan.RelativeDirectories.Contains("contexto\\2028-02\\Saida"));
            directories.Create(plan);
            var existing = Path.Combine(workspace, plan.TargetDirectory!, "existente.txt");
            File.WriteAllText(existing, "preservado");
            directories.Create(plan);
            Check(File.ReadAllText(existing) == "preservado");
            Check(Directory.Exists(Path.Combine(workspace, "contexto", "2028-02", "Saida", "Revisoes")));
        });
        test("S02 Diretório diário ISO e sem criação antecipada", () =>
        {
            var plan = directories.Preview(workspace, template, date, true);
            directories.Create(plan);
            Check(Directory.Exists(Path.Combine(workspace, "contexto", "2028-02", "2028-02-29")));
            Check(!Directory.Exists(Path.Combine(workspace, "contexto", "2028-02", "2028-02-28")));
            Check(!Directory.Exists(Path.Combine(workspace, "contexto", "2028-02", "2028-02-01")));
        });
        test("S02 Template sem agrupamento mensal", () =>
        {
            var plain = template with { Destination = "simples", Monthly = false };
            Check(directories.Preview(workspace, plain, date, false).TargetDirectory == "simples");
            Check(directories.Preview(workspace, plain, date, true).TargetDirectory == "simples\\2028-02-29");
        });
        test("S02 Colisão de pasta com arquivo impede alteração", () =>
        {
            var collision = Path.Combine(workspace, "ocupado");
            File.WriteAllText(collision, "preservar");
            Reject(() => directories.Preview(workspace, template with { Destination = "ocupado", Monthly = false }, date, false));
            Reject(() => directories.Preview(workspace, template with { Destination = "ocupado\\filho", Monthly = false }, date, false));
            Check(File.ReadAllText(collision) == "preservar");
        });
        foreach (var relative in new[] { "..", "..\\outside", "contexto\\..\\..\\outside", outside,
                     "destino:stream", "\\\\servidor\\pasta", "destino\\CON", "destino\\", "destino. " })
            test($"S02 Limites de navegação: {relative}", () => Reject(() => explorer.List(workspace, relative)));
        test("S02 Listagem rasa de metadados", () =>
        {
            var entries = explorer.List(workspace, "");
            Check(entries.Any(e => e.Name == "destino" && e.IsDirectory));
            Check(entries.Single(e => e.Name == "ocupado").Type == "arquivo");
            Check(entries.All(e => !e.RelativePath.Contains("2028-02-29")));
            var file = explorer.List(workspace, "contexto\\2028-02").Single(e => e.Name == "existente.txt");
            Check(file.Size == 10 && !file.IsDirectory && file.Modified > DateTime.MinValue);
        });
        test("S02 Workspace removido e navegação indisponível", () =>
        {
            Reject(() => explorer.List(Path.Combine(root, "ausente"), ""));
            Reject(() => explorer.List(workspace, "ausente"));
        });
        test("S02 Área temporária e nomenclatura persistidas", () =>
        {
            Directory.CreateDirectory(Path.Combine(workspace, "temporario"));
            var options = new OrganizationOptions("{date}-{subject}-{description}", "temporario", workspace);
            optionsService.Save(options);
            Check(optionsService.Load() == options);
            Reject(() => optionsService.Save(options with { TemporaryDirectory = "..\\outside" }));
            Reject(() => optionsService.Save(options with { TemporaryDirectory = "ausente" }));
            Reject(() => optionsService.Save(options with { NamingPattern = "{unknown}" }));
        });
        foreach (var invalid in new[] { "{", "null", "{\"NamingPattern\":null}", "{\"NamingPattern\":\"{other}\"}",
                     "{\"TemporaryDirectory\":\"../fora\"}" })
            test($"S02 Preferências inválidas: {invalid}", () =>
            {
                var path = Path.Combine(config, "invalid-options.json");
                File.WriteAllText(path, invalid);
                Reject(() => new OrganizationOptionsService(path).Load());
                Check(File.ReadAllText(path) == invalid);
            });
        test("S02 Configuração local inválida não encerra o viewmodel", () =>
        {
            var invalidTemplates = Path.Combine(config, "broken-templates.json");
            File.WriteAllText(invalidTemplates, "{");
            var broken = new OrganizationViewModel(new TemplateService(invalidTemplates), optionsService, new FakeDesktop());
            Check(broken.Message.Contains("broken-templates.json") && broken.Templates.Count == 0);
            broken.ReloadLocalCommand.Execute(null);
            Check(broken.Message.Contains("preservado"));
            var invalidOptions = Path.Combine(config, "broken-options.json");
            File.WriteAllText(invalidOptions, "null");
            var second = new OrganizationViewModel(templateService, new OrganizationOptionsService(invalidOptions), new FakeDesktop());
            Check(second.Message.Contains("broken-options.json"));
        });
        test("S02 Nome usa data do contexto, normaliza e mantém extensão", () =>
        {
            Check(NamingService.Suggest(date, "Ação técnica", "revisão: final?", source, NamingService.DefaultPattern)
                == "2028-02-29_ACAO_TECNICA_REVISAO_FINAL.PDF");
            Check(NamingService.Suggest(date, "ação", "", source, NamingService.DefaultPattern) == "2028-02-29_ACAO.PDF");
            Check(NamingService.Suggest(date, "ação", "", source, "{subject}-{date}") == "ACAO-2028-02-29.PDF");
        });
        foreach (var name in new[] { "CON.PDF", "prn.PDF", "AUX.PDF", "NUL.PDF", "COM1.PDF", "LPT9.PDF", "COM¹.PDF",
                     "..\\escape.PDF", "C:\\escape.PDF", "pasta/nome.PDF", "arquivo:stream.PDF", "arquivo?.PDF", "arquivo.PDF.",
                     "arquivo.PDF ", "arquivo.pdf", "arquivo.txt", "CON .PDF", "a\0.PDF" })
            test($"S02 Nome inválido/reservado: {name.Replace('\0', '?')}", () => Reject(() => NamingService.ValidateFileName(name, source)));
        test("S02 Arquivo sem extensão é preservado", () =>
        {
            Check(NamingService.Suggest(date, "assunto", "", "origem", NamingService.DefaultPattern) == "2028-02-29_ASSUNTO");
            Reject(() => NamingService.ValidateFileName("nome.txt", "origem"));
        });
        test("S02 Revisões sugeridas sem sobrescrita", () =>
        {
            var taken = new[] { "nome.PDF", "nome_R02.PDF" };
            Check(NamingService.SuggestRevision("nome.PDF", n => taken.Contains(n)) == "nome_R03.PDF");
            Check(NamingService.SuggestRevision("nome_R02.PDF", n => taken.Contains(n)) == "nome_R03.PDF");
        });
        test("S02 Prévia da cópia não escreve", () =>
        {
            var plan = copy.Preview(workspace, source, "destino", "copia.PDF");
            Check(plan.FinalPath == Path.Combine(destination, "copia.PDF"));
            Check(Directory.GetFileSystemEntries(destination).Length == 0);
        });
        test("S02 Cópia íntegra e origem preservada", () =>
        {
            var result = copy.Copy(copy.Preview(workspace, source, "destino", "copia.PDF"));
            Check(result.Bytes == bytes.Length && result.Sha256 == Convert.ToHexString(hash));
            Check(SHA256.HashData(File.ReadAllBytes(result.Destination)).SequenceEqual(hash));
            Check(File.ReadAllBytes(source).SequenceEqual(bytes));
            Check(!Directory.GetFiles(destination, "*.partial").Any());
        });
        test("S02 Conflito durante confirmação preserva arquivo existente", () =>
        {
            var plan = copy.Preview(workspace, source, "destino", "conflito.PDF");
            File.WriteAllText(plan.FinalPath, "anterior");
            Reject(() => copy.Copy(plan));
            Check(File.ReadAllText(plan.FinalPath) == "anterior");
            try { copy.Preview(workspace, source, "destino", "conflito.PDF"); }
            catch (IOException ex) { Check(ex.Message.Contains("_R02")); return; }
            throw new Exception("Conflito deveria sugerir revisão.");
        });
        test("S02 Planos modificados não contornam a validação", () =>
        {
            Reject(() => directories.Create(new DirectoryPlan(workspace, ["..\\outside\\escape"])));
            Reject(() => copy.Copy(new CopyPlan(workspace, source, "destino", "..\\escape.PDF")));
            Reject(() => copy.Copy(new CopyPlan(workspace, source, outside, "escape.PDF")));
            Check(!File.Exists(Path.Combine(outside, "escape.PDF")));
        });
        test("S02 Origem bloqueada e destino fora do workspace", () =>
        {
            var plan = copy.Preview(workspace, source, "destino", "bloqueado.PDF");
            using (var locked = new FileStream(source, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                Reject(() => copy.Copy(plan));
            Check(!File.Exists(plan.FinalPath));
            Reject(() => copy.Preview(workspace, source, outside, "escape.PDF"));
            Reject(() => copy.Preview(workspace, source, "..\\outside", "escape.PDF"));
            Reject(() => copy.Preview(workspace, plan.FinalPath, "destino", "outro.PDF"));
        });
        test("S02 Mesmo arquivo e diretório como origem são rejeitados", () =>
        {
            Reject(() => copy.Preview(workspace, Path.Combine(destination, "copia.PDF"), "destino", "copia.PDF"));
            Reject(() => copy.Preview(workspace, destination, "destino", "arquivo"));
        });
        test("S02 Arquivo vazio é copiado e verificado", () =>
        {
            var empty = Path.Combine(outside, "vazio.txt");
            File.WriteAllText(empty, "");
            var result = copy.Copy(copy.Preview(workspace, empty, "destino", "vazio.txt"));
            Check(result.Bytes == 0 && File.Exists(result.Destination));
        });
        test("S02 Arquivo offline não é lido/hidratado", () =>
        {
            var offline = Path.Combine(outside, "offline.txt");
            File.WriteAllText(offline, "fictício");
            File.SetAttributes(offline, File.GetAttributes(offline) | FileAttributes.Offline);
            try { Reject(() => copy.Preview(workspace, offline, "destino", "offline.txt")); }
            finally { File.SetAttributes(offline, FileAttributes.Normal); }
        });
        test("S02 Permissão insuficiente: criação e cópia preservam origem", () =>
        {
            var denied = Directory.CreateDirectory(Path.Combine(workspace, "negado"));
            var original = denied.GetAccessControl();
            var restricted = denied.GetAccessControl();
            restricted.AddAccessRule(new FileSystemAccessRule(WindowsIdentity.GetCurrent().User!,
                FileSystemRights.CreateDirectories | FileSystemRights.CreateFiles, AccessControlType.Deny));
            denied.SetAccessControl(restricted);
            try
            {
                Reject(() => directories.Create(directories.Preview(workspace,
                    template with { Destination = "negado", Monthly = false, Subdirectories = ["filho"] }, date, false)));
                Reject(() => copy.Copy(copy.Preview(workspace, source, "negado", "negado.PDF")));
                Check(File.ReadAllBytes(source).SequenceEqual(bytes));
            }
            finally { denied.SetAccessControl(original); }
        });
        test("S02 Junction não permite navegar, criar, copiar ou configurar temporário", () =>
        {
            var junction = Path.Combine(workspace, "atalho");
            CreateJunction(junction, outside);
            try
            {
                Check(explorer.List(workspace, "").Single(e => e.Name == "atalho").IsBlocked);
                Reject(() => explorer.List(workspace, "atalho"));
                Reject(() => directories.Preview(workspace, template with { Destination = "atalho" }, date, false));
                Reject(() => copy.Preview(workspace, source, "atalho", "escape.PDF"));
                Reject(() => optionsService.Save(new OrganizationOptions(TemporaryDirectory: "atalho", TemporaryWorkspace: workspace)));
                Reject(() => copy.Preview(workspace, Path.Combine(junction, "origem.PDF"), "destino", "via-link.PDF"));
                using var guard = new WorkspaceBoundary(workspace).Lock("destino");
                try { Reject(() => Directory.Move(destination, destination + "-movido")); }
                finally
                {
                    if (Directory.Exists(destination + "-movido")) Directory.Move(destination + "-movido", destination);
                }
            }
            finally { Directory.Delete(junction); }
        });
        test("S02 Plano revalidado se junction aparece após prévia", () =>
        {
            var plan = directories.Preview(workspace, template with { Destination = "troca" }, date, false);
            var junction = Path.Combine(workspace, "troca");
            CreateJunction(junction, outside);
            try { Reject(() => directories.Create(plan)); Check(!Directory.Exists(Path.Combine(outside, "2028-02"))); }
            finally { Directory.Delete(junction); }
        });
        test("S02 Workspace sob ancestral junction é rejeitado", () =>
        {
            Directory.CreateDirectory(Path.Combine(outside, "interno"));
            var junction = Path.Combine(root, "workspace-link");
            CreateJunction(junction, outside);
            try { Reject(() => explorer.List(Path.Combine(junction, "interno"), "")); }
            finally { Directory.Delete(junction); }
        });

        var desktop = new FakeDesktop { Source = source };
        var vm = new OrganizationViewModel(templateService, optionsService, desktop);
        vm.SetWorkspace(workspace);
        test("S02 Viewmodel exige prévia, invalida alterações e permite cancelamento", () =>
        {
            vm.SelectedTemplate = vm.Templates.Single();
            vm.ContextDate = "2028-03-17";
            vm.PreviewDayCommand.Execute(null);
            Check(vm.Preview.Contains("2028-03-17"));
            vm.ContextDate = "2028-03-18";
            vm.CreateDirectoriesCommand.Execute(null);
            Check(!Directory.Exists(Path.Combine(workspace, "contexto", "2028-03")));
            vm.PreviewDayCommand.Execute(null);
            desktop.Confirmation = false;
            vm.CreateDirectoriesCommand.Execute(null);
            Check(vm.Message.Contains("cancelada"));
            Check(!Directory.Exists(Path.Combine(workspace, "contexto", "2028-03")));
        });
        test("S02 Fluxo de diretórios, navegação e histórico", () =>
        {
            desktop.Confirmation = true;
            vm.PreviewDayCommand.Execute(null);
            vm.CreateDirectoriesCommand.Execute(null);
            Check(Directory.Exists(Path.Combine(workspace, "contexto", "2028-03", "2028-03-18")));
            vm.BrowsePath = "";
            vm.BrowseCommand.Execute(null);
            vm.SelectedEntry = vm.Entries.Single(e => e.Name == "contexto");
            vm.OpenEntryCommand.Execute(null);
            Check(vm.CurrentDirectory == "contexto");
            vm.BackCommand.Execute(null);
            Check(vm.CurrentDirectory == "(raiz do workspace)");
        });
        test("S02 Temporário seleciona origem sem organização automática", () =>
        {
            var path = Path.Combine(workspace, "temporario", "entrada.PDF");
            File.WriteAllText(path, "temporário fictício");
            vm.RefreshTemporaryCommand.Execute(null);
            vm.SelectedTemporaryEntry = vm.TemporaryEntries.Single();
            vm.UseTemporaryCommand.Execute(null);
            Check(vm.Source == path && File.Exists(path));
            vm.SetWorkspace(outside);
            Check(vm.TemporaryPath == "" && vm.TemporaryEntries.Count == 0);
            vm.SetWorkspace(workspace);
        });
        test("S02 Cópia confirmada e cancelada pelo viewmodel", () =>
        {
            vm.ChooseSourceCommand.Execute(null);
            vm.ContextDate = "2028-03-18";
            vm.Subject = "teste";
            vm.Description = "";
            vm.Destination = "destino";
            vm.SuggestNameCommand.Execute(null);
            vm.PreviewCopyCommand.Execute(null);
            desktop.Confirmation = false;
            vm.ConfirmCopyAsync().GetAwaiter().GetResult();
            Check(!File.Exists(Path.Combine(destination, vm.FileName)));
            desktop.Confirmation = true;
            vm.ConfirmCopyAsync().GetAwaiter().GetResult();
            Check(File.Exists(Path.Combine(destination, vm.FileName)) && vm.Message.Contains("SHA-256"));
            Check(File.ReadAllBytes(source).SequenceEqual(bytes));
        });
        test("S02 Editar nome invalida a confirmação anterior da cópia", () =>
        {
            vm.Source = source;
            vm.Destination = "destino";
            vm.FileName = "antes.PDF";
            vm.PreviewCopyCommand.Execute(null);
            vm.FileName = "depois.PDF";
            vm.ConfirmCopyAsync().GetAwaiter().GetResult();
            Check(vm.Message.Contains("prévia"));
            Check(!File.Exists(Path.Combine(destination, "antes.PDF")) && !File.Exists(Path.Combine(destination, "depois.PDF")));
        });
        test("S02 Tela completa abre com cinco áreas e controles funcionais", () =>
        {
            var settings = new SettingsService(Path.Combine(config, "settings.json"));
            Check(settings.Save(workspace).IsReady);
            var mainVm = new MainViewModel(settings, new FakePicker(), vm);
            var window = new MainWindow(mainVm);
            try
            {
                window.Show();
                window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
                var view = FindChild<OrganizationView>(window)!;
                var tabs = (TabControl)view.FindName("NavigationTabs");
                Check(tabs.Items.Count == 5);
                vm.SelectedTemplate = vm.Templates.Single();
                vm.ContextDate = "2028-03-18";
                vm.Source = source;
                vm.Destination = "destino";
                vm.BrowsePath = "";
                vm.BrowseCommand.Execute(null);
                var screenshotIndex = 0;
                foreach (TabItem tab in tabs.Items)
                {
                    tabs.SelectedItem = tab;
                    window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
                    Check(tab.IsSelected);
                    SaveScreenshot(window, $"sprint-02-tab-{screenshotIndex++}.png");
                    if (tabs.SelectedIndex == 2)
                    {
                        var row = FindChild<GridViewRowPresenter>(view);
                        Check(row?.Content is WorkspaceEntry && row.Columns.Count == 4);
                    }
                }
                tabs.SelectedIndex = 0;
                vm.PreviewDayCommand.Execute(null);
                window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
                SaveScreenshot(window, "sprint-02-window.png");
            }
            finally { window.Close(); }
        });
    }

    private static void SaveScreenshot(MainWindow window, string name)
    {
        // Local evidence only, intentionally ignored by Git.
        var artifacts = Path.Combine(Environment.CurrentDirectory, "artifacts");
        Directory.CreateDirectory(artifacts);
        var bitmap = new RenderTargetBitmap((int)window.ActualWidth, (int)window.ActualHeight, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(window);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var image = File.Create(Path.Combine(artifacts, name));
        encoder.Save(image);
    }

    private static T? FindChild<T>(System.Windows.DependencyObject parent) where T : System.Windows.DependencyObject
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is T match) return match;
            var nested = FindChild<T>(child);
            if (nested is not null) return nested;
        }
        return null;
    }

    private static void CreateJunction(string link, string target)
    {
        var start = new ProcessStartInfo("cmd.exe") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
        start.ArgumentList.Add("/c");
        start.ArgumentList.Add("mklink");
        start.ArgumentList.Add("/J");
        start.ArgumentList.Add(link);
        start.ArgumentList.Add(target);
        using var process = Process.Start(start)!;
        process.WaitForExit();
        if (process.ExitCode != 0) throw new IOException("Não foi possível criar a junction fictícia: " + process.StandardError.ReadToEnd());
    }

    private static void Reject(Action action)
    {
        try { action(); }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException) { return; }
        throw new Exception("Operação insegura/inválida deveria ter sido rejeitada.");
    }

    private static void Check(bool condition)
    {
        if (!condition) throw new Exception("Condição esperada não atendida.");
    }

    private sealed class FakeDesktop : IDesktopActions
    {
        public string? Source { get; set; }
        public bool Confirmation { get; set; }
        public string? PickSource() => Source;
        public bool Confirm(string title, string text) => Confirmation;
    }

    private sealed class FakePicker : IWorkspacePicker { public string? Pick() => null; }
}
