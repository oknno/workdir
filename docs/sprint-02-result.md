# Sprint 02 — Resultado

Data: 2026-11-18. Versão: 0.2.0. Branch: `feat/workdir-file-organization`.
Baseline Git: `beb588f` — fundação da Sprint 01.
Status: implementação e validações automatizadas concluídas; aguardando homologação do responsável.

## 1. Resumo executivo

A Sprint 02 implementa organização de arquivos por templates e contextos,
exploração do workspace, área temporária e cópia assistida com nomenclatura
configurável. Preserva a identidade CLI-like, a aplicação única WPF e a operação
local sem banco ou dependências externas.

Na retomada foram preservadas todas as alterações existentes. Não houve nova
funcionalidade ou refatoração: foram executadas as verificações finais e concluída
a documentação. Resultado final: **88/88 testes aprovados**, incluindo os 19 testes
originais, e **build Release com 0 avisos e 0 erros**.

## 2. Funcionalidades e revisão de escopo

| Requisito | Implementação e evidência |
| --- | --- |
| F01 — Templates | Criar, editar e usar templates em JSON local; nome, destino relativo, subdiretórios textuais e agrupamento mensal opcional. Persistência e validação testadas. |
| F02 — Estruturas mensais | Seleção de contexto e mês `AAAA-MM`, prévia com pais necessários, confirmação e criação idempotente. Conteúdo anterior preservado nos testes. |
| F03 — Diretórios diários | Data `AAAA-MM-DD` e contexto; criação explícita somente para a data solicitada. Testado inclusive em ano bissexto. |
| F04 — Exploração | Listagem rasa com nome, tipo, tamanho e modificação; navegação, histórico, pasta acima e abertura explícita pelo shell. Caminhos e linhas renderizadas testados. |
| F05 — Temporário | Subdiretório existente dentro do workspace, associado a ele nas preferências; listagem e seleção de origem sem organização automática. |
| F06 — Cópia assistida | Origem nativa ou temporária, contexto/destino, data, descrição opcional, nome editável, caminho final, confirmação e verificação SHA-256/tamanho. |
| F07 — Nomenclatura | Padrão configurável com tokens, normalização, extensão preservada, nomes reservados/travessia rejeitados e revisão sugerida em conflitos. |

A interface tem Hoje, Templates, Explorar, Temporário e Configurações, com tema
escuro, tipografia monoespaçada, listas compactas, bordas discretas e feedback
textual. Controles presentes possuem comportamento implementado.

Não foram implementados pesquisa avançada, diário, tags, comandos internos,
atalhos globais, monitoramento automático, IA ou integrações além da abertura
explícita pelo shell do Windows. Nenhuma regra de empresa ou departamento foi
incorporada. Não houve commit, push, merge ou publicação.

## 3. Arquivos alterados

Arquivos existentes atualizados:

- `.gitignore`, `README.md`.
- `docs/product.md`, `docs/architecture.md`, `docs/roadmap.md`.
- `src/Workdir/App.xaml.cs`, `src/Workdir/Workdir.csproj`.
- `src/Workdir/ViewModels/MainViewModel.cs`.
- `src/Workdir/Views/MainWindow.xaml` e code-behind.
- `tests/Workdir.Tests/Program.cs`: chamada à suíte adicional; testes anteriores preservados.

Arquivos novos:

- `Models/DirectoryTemplate.cs`: templates, preferências, metadados e planos.
- `Services/LocalJsonFile.cs`, `TemplateService.cs`, `OrganizationOptionsService.cs`.
- `Services/WorkspaceBoundary.cs`, `DirectoryService.cs`, `ExplorerService.cs`.
- `Services/NamingService.cs`, `CopyService.cs`, `DesktopActions.cs`.
- `ViewModels/OrganizationViewModel.cs`, `AsyncRelayCommand.cs`.
- `Views/OrganizationView.xaml` e code-behind.
- `tests/Workdir.Tests/Sprint02Tests.cs` e este relatório.

Os caminhos abreviados de Models, Services, ViewModels e Views acima pertencem a
`src/Workdir/`. A solution e os projetos permanecem os mesmos.

## 4. Decisões técnicas e segurança operacional

- C#/.NET 10/WPF e MVVM simples, com composição manual e nenhum pacote novo.
- `templates.json` e `organization.json` em `%LOCALAPPDATA%\Workdir\`,
  preservando o contrato original de `settings.json`.
- A origem pode ser externa somente por escolha explícita; navegação interna,
  área temporária e destinos são limitados ao workspace.
- Inspeção de tags reparse e handles Win32 dos ancestrais bloqueiam junctions e
  links simbólicos, inclusive em ancestrais do workspace. Os planos são
  revalidados antes da execução.
- Metadados de nuvem não provocam leitura de conteúdo. Arquivos marcados como
  somente online são recusados antes da cópia/abertura.
- Cópia em streaming com buffer de 128 KiB, origem protegida contra escrita,
  verificação por SHA-256/tamanho e publicação do nome final sem sobrescrita.
- O arquivo interno parcial só recebe o nome final após validação. Isso não move
  o documento original. Em falhas, parciais não são excluídos automaticamente.
- Substituição de JSON e limpeza de temporários próprios restringem-se às
  configurações locais; nenhum documento preexistente é substituído ou apagado.
- A cópia ocorre fora da thread da interface; fechamento normal e alterações do
  workspace aguardam sua conclusão. Nenhuma tarefa é iniciada automaticamente.

## 5. Validações pendentes identificadas e concluídas

A baseline informada na retomada era 85 testes aprovados. Havia uma rodada
intermediária de 88 aprovada, seguida de ajustes que ainda exigiam validação.
A execução final confirmou o estado atual completo.

| Verificação final | Resultado |
| --- | --- |
| Prévia com todos os diretórios pais e destino principal separado | Aprovada na suíte final; idempotência e destino continuam corretos. |
| Tipo de arquivo sem extensão | Aprovado: exibido como `arquivo`. |
| JSON inválido tratado sem encerramento do viewmodel | Aprovado. |
| Edição do nome invalida a confirmação anterior da cópia | Aprovado. |
| Cinco áreas e quatro colunas de metadados renderizadas | Aprovado, com capturas locais. |
| Compatibilidade com os 19 testes da Sprint 01 | Aprovada. |
| Suíte completa | 88/88 aprovados, código 0. |
| Build Release | 0 avisos, 0 erros, código 0. |
| Revisão de escopo e documentação | Concluída; recursos da Sprint 03 não implementados. |

Comandos finais executados:

```powershell
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
dotnet --version
dotnet build Workdir.sln --configuration Release --no-restore
dotnet run --project tests/Workdir.Tests --configuration Release --no-build
git diff --check
```

SDK confirmado: **10.0.404**, instalado em `%LOCALAPPDATA%\dotnet\`.
O build utilizou os assets já restaurados, sem adicionar dependências.
Build e testes de desktop foram executados fora do sandbox, com autorização.

Além do diff rastreado, os arquivos novos são conferidos com
`git -c core.autocrlf=false diff --no-index --check -- /dev/null <arquivo>`.
Nesse modo, código 1 sem diagnóstico indica apenas diferenças em relação a
`/dev/null`. Nenhum arquivo é adicionado ao índice por essa conferência.
Resultado: **aprovado**, sem diagnósticos de whitespace nos 38 arquivos conferidos.

## 6. Evidências operacionais

A suíte exercitou operações reais exclusivamente sobre arquivos fictícios em
uma pasta temporária exclusiva:

- Templates persistidos, recarregados e editados, com JSON inválido preservado.
- Prévia sem escrita, criação repetida preservando conteúdo e data diária única.
- Travessia, caminhos absolutos, nomes reservados e fluxos alternativos rejeitados.
- Navegação de um nível, histórico e metadados sem varredura recursiva.
- Junction real bloqueada em navegação, criação, destino, origem e temporário.
- Junction surgindo após a prévia e workspace sob ancestral junction rejeitados.
- Renomeação de diretório bloqueada enquanto os handles de validação estão abertos.
- Falha de permissão real por ACL e origem bloqueada com compartilhamento exclusivo.
- Arquivo marcado Offline recusado antes de leitura de conteúdo.
- Cópia de 320.017 bytes e arquivo vazio com integridade validada e origem intacta.
- Conflito após a prévia preservando o arquivo existente e sugerindo revisão.
- Confirmação simulada cancelada sem criação/cópia e confirmação aceita com sucesso.
- Janela WPF carregada, cinco áreas selecionáveis e linhas com quatro colunas.

Saída final:

```text
Compilação com êxito.
    0 Aviso(s)
    0 Erro(s)

PASS S02 Editar nome invalida a confirmação anterior da cópia
PASS S02 Tela completa abre com cinco áreas e controles funcionais
88/88 testes aprovados.
```

Capturas geradas pela execução final e disponíveis localmente:

- `artifacts/sprint-02-window.png`: Hoje com prévia de diretórios.
- `artifacts/sprint-02-tab-0.png` a `sprint-02-tab-4.png`: as cinco áreas.

As capturas são ignoradas pelo Git e não publicadas. A revisão visual confirmou
o estilo escuro/monoespaçado e a listagem de metadados. Nenhum documento real
ou configuração pessoal foi usado como fixture automatizada.

## 7. Limitações e pendências de homologação

- Homologação manual pelo responsável dos seletores nativos, confirmações,
  abertura no aplicativo padrão e no Explorador; os testes dos fluxos de cópia
  usam seleção e confirmação simuladas.
- A proteção por tags inclui links simbólicos; a fixture automatizada real usa
  junctions. Não foi criado link simbólico dependente de privilégios do Windows.
- OneDrive real não foi usado nos testes. A política de não hidratação foi
  verificada com atributo Offline em arquivo fictício; demais estados do
  provedor permanecem sujeitos à homologação no ambiente.
- Falta de espaço, queda de energia e interrupção forçada podem deixar parciais;
  não há remoção automática ou recuperação transacional. Pastas já criadas em
  falha intermediária são preservadas, sem rollback destrutivo.
- Não há cancelamento de cópia em andamento. Leitura de configuração, listagem
  e criação são síncronas; pastas grandes ou caminhos lentos podem afetar a resposta.
- Configurações/templates de múltiplas instâncias não têm coordenação de edição.
  Templates corrompidos exigem correção manual do JSON antes de novas gravações.
- Homologação de DPI, leitor de tela, caminhos longos e compartilhamentos de rede
  permanece pendente. Não há garantia de preservação de ACLs, ADS ou metadados de
  origem: a verificação da cópia cobre o conteúdo principal do arquivo.
- Distribuição self-contained, ícone próprio, atalho na área de trabalho e
  distribuição local sem privilégios administrativos, quando permitida, estão
  registrados na Sprint 04. Nada foi publicado nesta entrega.

## 8. Estado final do Git

Branch `feat/workdir-file-organization`, último commit mantido em `beb588f`.
Alterações da Sprint 02 permanecem no working tree, com arquivos modificados e
novos não rastreados. Nada foi colocado em staging. Builds, capturas,
configurações pessoais e parciais estão ignorados pelo Git.
São 11 arquivos rastreados modificados e 16 arquivos novos não rastreados.

Nenhum commit, push, merge ou publicação realizado.
