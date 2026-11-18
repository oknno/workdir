using System.Globalization;
using System.IO;
using System.Windows.Input;
using Workdir.Models;

namespace Workdir.ViewModels;

public sealed record CreationModeChoice(TemporalCreationMode? Value, string Label);

public sealed partial class OrganizationViewModel
{
    private static readonly IReadOnlyList<CreationModeChoice> ModeChoices =
    [
        new(null, "LEGADO — preservar escolha mensal/diária"),
        new(TemporalCreationMode.MONTHLY, "MONTHLY — estrutura mensal"),
        new(TemporalCreationMode.DAILY_ON_DEMAND, "DAILY_ON_DEMAND — uma data"),
        new(TemporalCreationMode.DAILY_FULL_MONTH, "DAILY_FULL_MONTH — todos os dias do mês")
    ];
    public IReadOnlyList<CreationModeChoice> CreationModes => ModeChoices;
    public IReadOnlyList<CreationModeChoice> LegacyModes { get; } = [ModeChoices[1], ModeChoices[2]];
    private CreationModeChoice _templateMode = ModeChoices[1];
    private CreationModeChoice _legacyMode = ModeChoices[2];

    public CreationModeChoice TemplateMode { get => _templateMode; set { if (value is not null) Set(ref _templateMode, value); } }
    public CreationModeChoice LegacyMode
    {
        get => _legacyMode;
        set { if (value is not null && Set(ref _legacyMode, value)) NotifyAll(); }
    }
    public bool IsLegacyTemplate => SelectedTemplate?.CreationMode is null;
    public TemporalCreationMode EffectiveCreationMode => SelectedTemplate?.CreationMode ?? LegacyMode.Value!.Value;
    public bool NeedsCreationDate => EffectiveCreationMode == TemporalCreationMode.DAILY_ON_DEMAND;
    public bool NeedsCreationMonth => !NeedsCreationDate;
    public string CreationModeLabel => SelectedTemplate is null ? "Selecione um contexto."
        : IsLegacyTemplate ? "Template legado: escolha a operação sem alterar o JSON."
        : CreationModes.First(choice => choice.Value == SelectedTemplate.CreationMode).Label;
    public ICommand PreviewStructureCommand { get; }

    private void PrepareSelectedDirectories()
    {
        Invalidate();
        var template = SelectedTemplate ?? throw new IOException("Selecione um template.");
        var date = NeedsCreationDate ? Date() : DateTime.TryParseExact(ContextMonth, "yyyy-MM", CultureInfo.InvariantCulture,
            DateTimeStyles.None, out var month) ? month : throw new IOException("Mês inválido. Use AAAA-MM.");
        var plan = template.CreationMode is null
            ? _directories.Preview(Workspace(), template, date, EffectiveCreationMode == TemporalCreationMode.DAILY_ON_DEMAND)
            : _directories.Preview(Workspace(), template, date);
        SetDirectoryPreview(plan);
    }

    private void SetDirectoryPreview(DirectoryPlan plan)
    {
        _directoryPlan = plan;
        _preview = "DIRETÓRIOS — caminhos relativos ao workspace:\n" + string.Join("\n",
            plan.Entries!.Select(entry => $"[{(entry.Exists ? "EXISTE" : "CRIAR")}] {entry.RelativePath}"));
        _message = "Confira a prévia e confirme a criação. Nenhuma alteração realizada ainda.";
    }
}
