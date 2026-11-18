# Sprint 01 — Resultado

Data: 2026-11-18. Versão: 0.1.0. Escopo: fundação e configuração somente.

## 1. Resumo executivo

Fundação implementada em C# / .NET 10 / WPF, com configuração local JSON,
interface escura de estética terminal e tratamento de falhas esperadas.
Build Release e 19 testes aprovados. O executável real abriu e encerrou normalmente.
Nenhuma funcionalidade da Sprint 02 foi implementada.

## 2. Estrutura criada

```text
workdir/
├── .gitattributes
├── .gitignore
├── global.json
├── Workdir.sln
├── README.md
├── src/Workdir/
│   ├── Models/AppSettings.cs
│   ├── Services/
│   │   ├── SettingsService.cs
│   │   └── WorkspacePicker.cs
│   ├── ViewModels/
│   │   ├── MainViewModel.cs
│   │   └── RelayCommand.cs
│   ├── Views/
│   │   ├── MainWindow.xaml
│   │   └── MainWindow.xaml.cs
│   ├── App.xaml
│   ├── App.xaml.cs
│   ├── AssemblyInfo.cs
│   └── Workdir.csproj
├── tests/Workdir.Tests/
│   ├── Program.cs
│   └── Workdir.Tests.csproj
└── docs/
    ├── product.md
    ├── architecture.md
    ├── roadmap.md
    └── sprint-01-result.md
```

`bin/`, `obj/` e `artifacts/` são artefatos locais ignorados pelo Git.

## 3. Funcionalidades implementadas

- Seleção de diretório existente pelo seletor nativo do Windows.
- Persistência em `%LOCALAPPDATA%\Workdir\settings.json` e recuperação na abertura.
- Releitura manual da configuração e revalidação de existência com Recarregar/F5.
- Estados sem configuração, inválido, indisponível e pronto.
- Cancelamento sem alteração e feedback de falhas de leitura/gravação.
- Caminho copiável, foco visível, Tab/Shift+Tab, botões e Ctrl+O.
- Data local, versão e indicação textual das funcionalidades futuras.

Nenhuma estrutura é criada dentro do diretório selecionado. A aplicação não enumera,
abre, move, renomeia ou exclui documentos do workspace. A navegação do seletor de
pastas é fornecida pelo shell do Windows, sob ação do usuário.

## 4. Decisões técnicas

- Solution `.sln` criada explicitamente com `--format sln`; alvo `net10.0-windows`
  necessário ao WPF. SDK 10.0.404 confirmado antes da implementação.
- Um projeto de aplicação, composição manual no `App` e MVVM com `INotifyPropertyChanged`
  e `ICommand`. Sem frameworks externos, DI, banco, rede ou telemetria.
- `System.Text.Json` do runtime; arquivo temporário exclusivo na mesma pasta de
  configuração antes da substituição do JSON. Falhas não apagam o JSON anterior.
- Runner de testes executável sem pacotes externos. Executar com `dotnet run`;
  `dotnet test` não descobre esta suíte.
- Finais de linha LF definidos em `.gitattributes`, incluindo os arquivos do template.

## 5. Build e testes

Ambiente validado: Windows x64, SDK 10.0.404, MSBuild 18.9.15 e runtime
Microsoft.WindowsDesktop.App 10.0.15.

Comandos executados:

```powershell
dotnet build Workdir.sln --configuration Release --ignore-failed-sources
dotnet build Workdir.sln --configuration Release --no-restore
dotnet run --project tests/Workdir.Tests --configuration Release --no-build
git diff --check
```

Resultado final do build: **0 avisos, 0 erros**, código de saída 0.
Resultado da suíte: **19/19 aprovados**, código de saída 0.

Cobertura: configuração ausente; oito entradas JSON inválidas; persistência em nova
instância; diretório desaparecido; seleção inválida; falhas reais de I/O por bloqueio
e colisão de caminho; cancelamento; seleção e notificações; manutenção do estado
anterior; recuperação; janela WPF e bindings; integridade do workspace fictício.
Todos os testes de persistência usam diretório temporário exclusivo, removido ao final.

## 6. Evidências de validação

O smoke test adicional do desktop produziu:

```text
PASS Executável real: janela 'Workdir' aberta.
PASS Ctrl+O abriu o seletor nativo de diretório.
PASS Escape cancelou a seleção e a tela confirmou configuração mantida.
PASS Fechamento normal do executável, código 0.
```

A captura `artifacts/sprint-01-window.png` foi inspecionada visualmente: tema escuro,
tipografia monoespaçada, bordas simples, dois comandos funcionais e feedback textual.
O script local `artifacts/desktop-smoke.ps1` reproduz esse teste em desktop Windows
disponível e focado. Ambos são evidências locais ignoradas pelo Git, sem publicação.

O SDK está instalado em pasta local neste ambiente. Para o smoke test do `.exe`,
`DOTNET_ROOT` foi definido no ambiente do processo usando a localização de `dotnet.exe`.
A primeira inicialização do SDK e as verificações de build/desktop precisaram de
execução fora do sandbox. A execução por `dotnet run` está documentada no README.

`git diff --check` passou. Como todos os arquivos são novos e ainda não estão no
índice, também foram conferidos individualmente com
`git -c core.autocrlf=false diff --no-index --check -- /dev/null <arquivo>`;
nenhum diagnóstico de whitespace permaneceu. Nesse modo, código 1 sem diagnóstico
apenas indica diferenças entre o arquivo novo e `/dev/null`.
Foi verificada a ausência de caminhos pessoais/corporativos e `PackageReference`
em `src/` e `tests/`. Os URIs XAML identificam namespaces e não geram acessos de rede.

## 7. Pendências e limitações

- Revisão e homologação pelo responsável pelo projeto antes de qualquer commit.
- A confirmação de uma pasta e sua persistência são testadas com seletor simulado;
  o seletor nativo foi validado no executável real para abertura e cancelamento.
  A confirmação completa pelo mouse permanece parte da homologação manual.
- Ainda não houve homologação em múltiplos monitores, escalas DPI ou leitor de tela.
- `Directory.Exists` não garante acesso futuro ao conteúdo; não há teste de escrita
  no workspace. Caminhos remotos podem sofrer latência do Windows.
- A configuração é síncrona e pequena; não há atualização automática nem detecção
  contínua de indisponibilidade. F5 permite revalidar.
- A distribuição depende do runtime instalado nesta sprint. Self-contained Windows
  x64 e demais recursos seguem o roadmap, sem publicação nesta entrega.

## 8. Estado final do Git

Branch `feat/workdir-foundation`, ainda sem commits. Arquivos novos não rastreados,
sem staging. `.gitignore` exclui builds, configurações pessoais e evidências locais.
Nenhum commit, push, merge ou publicação realizado.
