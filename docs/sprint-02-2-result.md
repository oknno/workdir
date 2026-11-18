# Sprint 02.2 — Geração temporal

Data: 2026-11-18. Versão: 0.2.2.
Branch preservada: `fix/workdir-temporal-generation`.
Baseline: `c78ea6e`, integração das Sprints 02 e 02.1 à main; 118 testes.

## Resultado

Três modos de geração configuráveis, campos mínimos em Hoje, prévia única com
caminhos relativos e resultado de criação efetivo. A interface CLI-like e o
resolvedor temporal existente foram preservados. Não há nova arquitetura,
dependência, banco, regra corporativa ou funcionalidade da Sprint 03.

**139/139 testes aprovados: 118 anteriores intactos + 21 novos.**
**Build Release: 0 avisos, 0 erros.** Smoke WPF e `git diff --check` aprovados.

## Modos e compatibilidade

| Modo | Entrada em Hoje | Operação |
| --- | --- | --- |
| `MONTHLY` | Ano e mês (`AAAA-MM`) | Cria o destino temporal do período e seus subdiretórios configurados. |
| `DAILY_ON_DEMAND` | Data (`AAAA-MM-DD`) | Cria somente os ancestrais, subpasta diária opcional e a data solicitada. |
| `DAILY_FULL_MONTH` | Ano e mês (`AAAA-MM`) | Cria todos os dias corridos do mês, sem subdiretórios mensais dentro dos dias. |

A geração completa utiliza `DateTime.DaysInMonth`, incluindo 28/29/30/31 dias,
finais de semana e feriados. Não há consulta de calendário externo. Cada data usa
`TemporalPaths.Context`, compartilhado com a diária sob demanda e Abrir pasta do dia.
Os campos `TemporalPattern`, `DailyDirectory`, `MonthCulture` e a compatibilidade
de `Monthly` mantêm suas funções. O modo define a operação; não substitui o padrão
de nomes. Se o padrão temporal for explicitamente vazio, não se impõe uma pasta
mensal adicional. Se incluir `{date}`, cada data do mês é resolvida individualmente.

O JSON recebe um campo opcional `CreationMode`, serializado como nome do modo.
Ausente/nulo preserva o estado legado, com mensal e diária disponíveis em uma
seleção operacional em Hoje, inicialmente diária como no fluxo anterior. Esse
estado aparece como LEGADO no editor para evitar conversão silenciosa e não é um
quarto modo de geração. Para fixar um dos três modos, o usuário o escolhe e salva.
Novos templates começam com `MONTHLY` no editor.

Carregar templates não grava configurações. Os caminhos e a operação de templates
anteriores continuam disponíveis; não há criação automática de todos os dias,
migração, renomeação ou reorganização de estruturas físicas. Nenhum JSON pessoal
foi modificado por esta execução.

## Interface e prévia

O editor tem um seletor simples de modo. Em Hoje aparecem somente data ou ano/mês
conforme o template. Há uma ação Prévia e uma ação Criar diretórios. A confirmação
explícita já existente permanece antes da escrita, com caminhos relativos.

```text
[EXISTE] rotina
[EXISTE] rotina\2028\02
[CRIAR] rotina\2028\02\Diario
[CRIAR] rotina\2028\02\Diario\2028-02-01
```

O plano completo continua incluindo os pais necessários. A condição existente é
observada na prévia e revalidada na execução; o resultado não usa a contagem da
prévia como se ela garantisse o estado futuro. Editar entradas invalida o plano.
Os comandos antigos mensal/diário permanecem como API de compatibilidade dos
testes, sem botões adicionais no fluxo novo.

## Resultado operacional e falhas parciais

Cada execução retorna caminhos efetivamente criados e preservados, sem duplicados.
A raiz do workspace não é contada; pais relativos necessários fazem parte do plano.
A criação de cada componente usa o retorno atômico de `CreateDirectoryW`, em vez
de inferir criação por um teste de existência anterior. Os handles e as verificações
de `WorkspaceBoundary` continuam envolvendo a operação, inclusive na preservação.
Nenhum arquivo pode ser substituído por diretório.

Exemplos do feedback inline:

```text
[OK] 8 diretórios criados.
[OK] Estrutura já existente. Nenhuma alteração necessária.
[OK] 3 criados / 5 preservados.
```

Em falha, `DirectoryCreationException` mantém um `DirectoryCreationResult` parcial,
com listas reais, caminho que falhou e detalhe do erro. Continua sendo uma
`IOException` para compatibilidade com os tratamentos existentes. A interface
captura o resultado e mostra, por exemplo:

```text
[ERROR] Falha na criação.
1 criados / 2 preservados.
Criados:
base\primeiro
Falha em base\negado\filho: Não foi possível criar o diretório. Acesso negado.
```

O texto do sistema pode variar conforme o idioma do Windows. A operação para na
primeira falha. Diretórios já criados permanecem; não há rollback destrutivo,
exclusão, movimentação, arquivo Markdown vazio ou pop-up de resultado adicional.
A área de feedback tem rolagem limitada para manter listas longas de resultados
parciais acessíveis sem ocupar toda a janela.
Conflitos e caminhos inseguros identificados na validação inicial são rejeitados
antes da primeira escrita. Falhas de permissão durante a execução mantêm o
progresso real e o histórico. Caminhos ainda não executados não são contados.

## Segurança e alterações

`WorkspaceBoundary` não foi modificado. Permanecem as rejeições a path traversal,
caminhos externos, junctions, symlinks e reparse points desconhecidos, além da
política Cloud Files anterior. Todas as escritas de teste usam diretórios
temporários exclusivos e documentos fictícios. A fixture de falha utiliza uma ACL
de negação temporária, restaurada ao finalizar, sem privilégios administrativos.
Não foram acessados documentos reais para exercitar a geração completa.

Arquivos de aplicação alterados: modelos em `DirectoryTemplate.cs`,
`DirectoryService.cs`, `TemplateService.cs`, `OrganizationViewModel.cs`,
`OrganizationView.xaml`, versão do projeto e versão exibida em `MainWindow.xaml`.
Novo arquivo de apresentação: `OrganizationViewModel.Temporal.cs`, parte do mesmo
viewmodel. `Program.cs` apenas passa a chamar a nova suíte
`TemporalGenerationTests.cs`. Os arquivos das suítes anteriores não foram editados.
README, arquitetura, produto e roadmap foram atualizados; relatórios anteriores
permanecem históricos.

## Validação e evidências

Ambiente confirmado: Windows e SDK .NET 10.0.404 já instalado.

```powershell
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
dotnet build Workdir.sln --configuration Release --no-restore --disable-build-servers -m:1
dotnet run --project tests/Workdir.Tests --configuration Release --no-build
git diff --check
```

Build e suíte completa terminaram com código 0. Nenhuma dependência foi instalada.
As verificações de desktop usam o usuário atual, sem solicitação de administrador.

Cobertura adicional (21 testes):

- Prévia, execução, ausência de arquivos e idempotência nos três modos.
- Calendários completos: fevereiro/2027, fevereiro/2028, abril/2028, janeiro/2028,
  fevereiro/2000 bissexto e fevereiro/2100 não bissexto; conjunto exato de datas.
- Mês completo sem subpasta diária e com `{date}` no padrão temporal.
- JSON legado sem alteração e persistência dos três nomes, rejeitando modo desconhecido.
- Contagem com estado mudando após a prévia, pais deduplicados e mistura de resultados.
- Conflito com arquivo preexistente sem sobrescrita.
- Falha parcial real por permissão, listas de resultados e histórico preservado.
- Limites de workspace nos três modos e rejeição de plano forjado.
- Campos mínimos, marcações relativas e seleção legada sem regravar JSON.
- Confirmação antes de escrever e feedback de idempotência sem novo pop-up.
- Smoke WPF dos três modos, visibilidade de campos e bindings do seletor.
- Feedback de falha parcial no viewmodel, com uma única confirmação anterior à escrita.

Saída final:

```text
Compilação com êxito.
    0 Aviso(s)
    0 Erro(s)
PASS S022 Smoke WPF dos três modos e seletor do template
PASS S022 Falha parcial aparece na interface sem confirmação adicional
139/139 testes aprovados.
```

Capturas locais geradas pelo smoke e inspecionadas, ignoradas pelo Git:
`artifacts/sprint-02-2-MONTHLY.png`, `sprint-02-2-DAILY_ON_DEMAND.png` e
`sprint-02-2-DAILY_FULL_MONTH.png`. A confirmação foi simulada nos testes, mantendo
o diálogo nativo já existente no produto. Arquivos novos também foram conferidos
individualmente com `git diff --no-index --check`, sem staging.

## Limitações e revisão pendente

- Geração completa e novo resultado ainda exigem homologação operacional no
  OneDrive real; a homologação das operações mensal/diária e SHA-256 anterior foi
  informada pelo responsável e não foi refeita com documentos reais.
- A listagem da prévia é uma observação, não uma reserva. Os contadores descrevem
  as criações desta execução e preservações verificadas; outro processo pode
  modificar o sistema de arquivos depois do encerramento.
- Criação e consultas de metadados continuam síncronas, limitadas a 2.000 caminhos
  únicos por plano. Não há coordenação transacional com provedores externos ou
  rollback de diretórios já criados após falha.
- Mantêm-se as limitações anteriores de caminhos longos, disponibilidade do
  provedor, acessibilidade/DPI e múltiplas instâncias. Nenhuma ampliação de escopo
  ou funcionalidade da Sprint 03 foi introduzida.

## Git

Branch `fix/workdir-temporal-generation`, HEAD mantido em `c78ea6e`.
Somente alterações locais para revisão, sem staging. Sem commit, push, merge ou publicação.
