using System.IO;
using System.Windows.Controls;
using System.Windows.Threading;
using Workdir.Services;
using Workdir.ViewModels;
using Workdir.Views;

namespace Workdir.Tests;

internal static class Program
{
    [STAThread]
    private static int Main()
    {
        var root = Path.Combine(Path.GetTempPath(), "Workdir.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        var failures = 0;
        var count = 0;
        void Test(string name, Action test)
        {
            count++;
            try { test(); Console.WriteLine($"PASS {name}"); }
            catch (Exception ex) { failures++; Console.WriteLine($"FAIL {name}: {ex}"); }
        }
        try
        {
            var workspace = Directory.CreateDirectory(Path.Combine(root, "workspace")).FullName;
            var document = Path.Combine(workspace, "ficticio.md");
            File.WriteAllText(document, "Documento fictício. Não modificar.");
            var before = File.ReadAllBytes(document);
            var settingsPath = Path.Combine(root, "config", "settings.json");
            var service = new SettingsService(settingsPath);

            Test("Configuração ausente não cria arquivos", () =>
            {
                Check(!service.Load().IsReady);
                Check(!Directory.Exists(Path.GetDirectoryName(settingsPath)));
            });
            foreach (var invalid in new[] { "{", "null", "{}", "[]", "{\"WorkspacePath\":42}",
                         "{\"WorkspacePath\":\"relativo\"}", "{\"WorkspacePath\":\"\"}",
                         "{\"WorkspacePath\":\"C:\\\\bad\\u0000path\"}" })
            {
                Test($"Configuração inválida: {invalid}", () =>
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(settingsPath)!);
                    File.WriteAllText(settingsPath, invalid);
                    Check(!service.Load().IsReady);
                    Check(File.ReadAllText(settingsPath) == invalid);
                });
            }
            Test("Persistência e recuperação em nova instância", () =>
            {
                Check(service.Save(workspace).IsReady);
                var loaded = new SettingsService(settingsPath).Load();
                Check(loaded.IsReady && loaded.WorkspacePath == workspace);
                Check(Directory.GetFiles(Path.GetDirectoryName(settingsPath)!).Length == 1);
            });
            Test("Diretório desaparecido preserva caminho e permite recuperação", () =>
            {
                var transient = Directory.CreateDirectory(Path.Combine(root, "transient")).FullName;
                Check(service.Save(transient).IsReady);
                Directory.Delete(transient);
                var loaded = service.Load();
                Check(!loaded.IsReady && loaded.WorkspacePath == transient);
                Check(service.Save(workspace).IsReady);
            });
            Test("Seleção inválida mantém JSON anterior", () =>
            {
                var json = File.ReadAllText(settingsPath);
                Check(!service.Save(Path.Combine(root, "inexistente")).IsReady);
                Check(!service.Save("relativo").IsReady);
                Check(File.ReadAllText(settingsPath) == json);
            });
            Test("Falha de leitura e gravação tratada", () =>
            {
                var blocked = Path.Combine(root, "blocked");
                File.WriteAllText(blocked, "arquivo bloqueia criação da pasta");
                Check(!new SettingsService(Path.Combine(blocked, "settings.json")).Save(workspace).IsReady);
                using var locked = new FileStream(settingsPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
                Check(!service.Load().IsReady);
                Check(!service.Save(workspace).IsReady);
            });
            var picker = new FakePicker();
            var vm = new MainViewModel(service, picker);
            Test("Cancelamento mantém workspace", () =>
            {
                picker.Path = null;
                vm.SelectWorkspaceCommand.Execute(null);
                Check(vm.WorkspaceDisplay == workspace && vm.Status == "READY");
                Check(vm.Message.Contains("cancelada"));
            });
            Test("Seleção pelo comando persiste e notifica", () =>
            {
                var notifications = 0;
                vm.PropertyChanged += (_, _) => notifications++;
                picker.Path = workspace;
                vm.SelectWorkspaceCommand.Execute(null);
                Check(notifications > 0 && vm.Status == "READY");
                Check(new SettingsService(settingsPath).Load().WorkspacePath == workspace);
            });
            Test("Falha de seleção mantém estado persistido", () =>
            {
                picker.Path = Path.Combine(root, "inexistente");
                vm.SelectWorkspaceCommand.Execute(null);
                Check(vm.WorkspaceDisplay == workspace && vm.Status == "READY");
                Check(vm.Message.Contains("anterior"));
            });
            Test("Recarregar detecta JSON corrompido e recuperação", () =>
            {
                File.WriteAllText(settingsPath, "{");
                vm.ReloadCommand.Execute(null);
                Check(vm.Status != "READY");
                picker.Path = workspace;
                vm.SelectWorkspaceCommand.Execute(null);
                Check(vm.Status == "READY");
            });
            Test("Janela WPF abre, aplica bindings e executa seleção", () =>
            {
                var window = new MainWindow(vm);
                try
                {
                    window.Show();
                    window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
                    Check(window.IsVisible && window.IsLoaded);
                    Check(((TextBox)window.FindName("WorkspacePathText")).Text == workspace);
                    var button = (Button)window.FindName("SelectWorkspaceButton");
                    Check(button.Command == vm.SelectWorkspaceCommand);
                    picker.Path = null;
                    button.Command.Execute(null);
                    window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
                    Check(((TextBlock)window.FindName("FeedbackText")).Text.Contains("cancelada"));
                    Check(window.InputBindings.Count == 2);
                }
                finally { window.Close(); }
            });
            Test("Workspace e documento fictício permanecem intactos", () =>
            {
                Check(File.ReadAllBytes(document).SequenceEqual(before));
                Check(Directory.GetFileSystemEntries(workspace).SequenceEqual(new[] { document }));
            });
            Sprint02Tests.Run(Path.Combine(root, "sprint02"), Test);
            Sprint021Tests.Run(Path.Combine(root, "sprint021"), Test);
            DailyStructureTests.Run(Path.Combine(root, "daily-separation"), Test);
            TemporalGenerationTests.Run(Path.Combine(root, "temporal-generation"), Test);
            ProductivityTests.Run(Path.Combine(root, "productivity"), Test);
        }
        finally
        {
            // Only the GUID directory created by this test run is removed.
            Directory.Delete(root, recursive: true);
        }
        Console.WriteLine($"{count - failures}/{count} testes aprovados.");
        return failures == 0 ? 0 : 1;
    }

    private static void Check(bool condition)
    {
        if (!condition) throw new InvalidOperationException("Condição esperada não atendida.");
    }

    private sealed class FakePicker : IWorkspacePicker
    {
        public string? Path { get; set; }
        public string? Pick() => Path;
    }
}
