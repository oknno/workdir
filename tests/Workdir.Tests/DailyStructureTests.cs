using System.IO;
using Workdir.Models;
using Workdir.Services;
using Workdir.ViewModels;

namespace Workdir.Tests;

internal static class DailyStructureTests
{
    public static void Run(string root, Action<string, Action> test)
    {
        foreach (var dailyFolder in new[] { "", "Diario" })
        {
            var workspace = Directory.CreateDirectory(Path.Combine(root, dailyFolder.Length == 0 ? "direto" : "subpasta")).FullName;
            var date = new DateTime(2028, 3, 17);
            var template = new DirectoryTemplate("Pessoal", "rotina", ["Entrada", "Saida\\Revisoes"],
                TemporalPattern: "{year}/{month}", DailyDirectory: dailyFolder);
            var service = new DirectoryService();
            var period = "rotina\\2028\\03";
            var day = Path.Combine(period, dailyFolder, "2028-03-17");
            var label = dailyFolder.Length == 0 ? "sem subpasta" : "com subpasta";

            test($"Diária {label}: prévia separada da estrutura mensal", () =>
            {
                var monthly = service.Preview(workspace, template, date, false);
                var daily = service.Preview(workspace, template, date, true);
                Check(monthly.TargetDirectory == period && daily.TargetDirectory == day);
                Check(monthly.RelativeDirectories.Contains(Path.Combine(period, "Entrada")));
                Check(monthly.RelativeDirectories.Contains(Path.Combine(period, "Saida", "Revisoes")));
                var expected = dailyFolder.Length == 0
                    ? new[] { "rotina", "rotina\\2028", period, day }
                    : new[] { "rotina", "rotina\\2028", period, Path.Combine(period, dailyFolder), day };
                Check(daily.RelativeDirectories.SequenceEqual(expected));
                Check(Directory.GetFileSystemEntries(workspace).Length == 0);
            });

            test($"Diária {label}: execução não replica subpastas mensais", () =>
            {
                var daily = service.Preview(workspace, template, date, true);
                service.Create(daily);
                service.Create(daily);
                var fullDay = Path.Combine(workspace, day);
                Check(Directory.Exists(fullDay) && Directory.GetFileSystemEntries(fullDay).Length == 0);
                Check(!Directory.Exists(Path.Combine(workspace, period, "Entrada")));
                service.Create(service.Preview(workspace, template, date, false));
                Check(Directory.Exists(Path.Combine(workspace, period, "Entrada")));
                Check(Directory.Exists(Path.Combine(workspace, period, "Saida", "Revisoes")));
                Check(Directory.GetFileSystemEntries(fullDay).Length == 0);
            });

            test($"Diária {label}: reutilização preserva histórico manual", () =>
            {
                var currentManual = Directory.CreateDirectory(Path.Combine(workspace, day, "Entrada")).FullName;
                var historical = Directory.CreateDirectory(Path.Combine(workspace, period, dailyFolder, "2028-03-16", "Saida")).FullName;
                var first = Path.Combine(currentManual, "documento-ficticio.txt");
                var second = Path.Combine(historical, "registro-ficticio.md");
                File.WriteAllText(first, "Preservar estrutura manual do dia.");
                File.WriteAllText(second, "Preservar histórico, sem migração.");
                var files = new[] { first, second }.ToDictionary(p => p, File.ReadAllBytes);
                var before = Directory.GetFileSystemEntries(workspace, "*", SearchOption.AllDirectories).Order().ToArray();
                var plan = service.Preview(workspace, template, date, true);
                Check(!plan.RelativeDirectories.Contains(Path.Combine(day, "Entrada")));
                service.Create(plan);
                service.Create(plan);
                var after = Directory.GetFileSystemEntries(workspace, "*", SearchOption.AllDirectories).Order().ToArray();
                Check(before.SequenceEqual(after));
                foreach (var file in files) Check(File.ReadAllBytes(file.Key).SequenceEqual(file.Value));
            });

            test($"Diária {label}: pasta do dia compartilha resolvedor", () =>
            {
                var templates = new TemplateService(Path.Combine(workspace, "config", "templates.json"));
                templates.Save(template);
                var vm = new OrganizationViewModel(templates,
                    new OrganizationOptionsService(Path.Combine(workspace, "config", "organization.json")), new FakeDesktop());
                vm.SetWorkspace(workspace);
                vm.SelectedTemplate = vm.Templates.Single();
                var today = service.Preview(workspace, template, DateTime.Today, true);
                service.Create(today);
                vm.SelectedSection = 1;
                vm.SelectedSection = 0;
                // RelevantDirectories and OpenDayCommand both use DayPath -> TemporalPaths.Context.
                Check(vm.RelevantDirectories.Contains(today.TargetDirectory!));
                Check(today.TargetDirectory == TemporalPaths.Context(template, DateTime.Today, true));
            });
        }
    }

    private static void Check(bool condition)
    {
        if (!condition) throw new InvalidOperationException("Separação mensal/diária ou preservação não atendida.");
    }
    private sealed class FakeDesktop : IDesktopActions
    {
        public string? PickSource() => null;
        public bool Confirm(string title, string text) => true;
    }
}
