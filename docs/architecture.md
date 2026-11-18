# Arquitetura mínima

Uma aplicação C# / .NET 10 / WPF com MVVM simples e um projeto executável de
testes. Sem pacotes externos, framework MVVM, container de DI, WebView, Electron,
banco de dados, telemetria ou serviços de rede. O alvo é `net10.0-windows`;
a solution permanece em formato `.sln`.

## Responsabilidades

| Componente | Responsabilidade |
| --- | --- |
| `App` | Composição manual dos serviços, viewmodels e janela. |
| `AppSettings` / `SettingsService` | Workspace e persistência original da Sprint 01. |
| `DirectoryTemplate`, `OrganizationOptions` e planos | Contratos de templates, preferências, metadados e prévias. |
| `LocalJsonFile<T>` | Persistência dos JSON adicionais, com temporário na pasta local antes da substituição. |
| `TemplateService` | Validação, carregamento, criação e edição de templates. |
| `OrganizationOptionsService` | Nomenclatura configurável e área temporária associada ao workspace. |
| `WorkspaceBoundary` | Caminhos relativos, limites, handles dos ancestrais e inspeção de reparse points. |
| `DirectoryService` | Prévia completa e criação idempotente de diretórios. |
| `ExplorerService` | Metadados de um nível e abertura explícita pelo shell do Windows. |
| `NamingService` | Tokens, normalização, validação Windows, extensão e sugestões de revisão. |
| `CopyService` | Cópia sem sobrescrita e verificação de tamanho/SHA-256. |
| `WorkspacePicker` / `DesktopActions` | Seletores nativos e confirmação; interfaces permitem testes sem interação manual. |
| `MainViewModel` | Configuração do workspace e integração com o estado de organização. |
| `OrganizationViewModel` | Estado das sete áreas, histórico, prévias e confirmação das operações. |
| `OrganizationViewModel.Operational` | Parte do mesmo viewmodel: formulários sob demanda, sugestão/prévia automática e ações rápidas. |
| `OrganizationViewModel.Temporal` | Parte do mesmo viewmodel: seleção de modo, compatibilidade legada, campos de data/período e prévia relativa. |
| `TemporalPaths` | Expansão dos quatro tokens temporais e compatibilidade com templates anteriores. |
| `SearchService` / `SearchQuery` | Percurso explícito por metadados, filtros e leitura restrita de Markdown local para tags; cancelamento e limites. |
| `JournalService` / `JournalSnapshot` | Consulta diária, versão SHA-256, validação de conteúdo, gravação parcial e publicação com preservação do conteúdo anterior. |
| `MarkdownTags` / `InternalCommand` | Convenção de tags no Markdown e parser fechado dos oito comandos internos. |
| `OrganizationViewModel.Productivity` | Pesquisa assíncrona com publicação no dispatcher, editor diário, navegação por dias e comandos da interface. |
| `RelayCommand` / `AsyncRelayCommand` | Comandos simples, sem framework. |
| `MainWindow` / `OrganizationView` | Shell visual e sete áreas em XAML, sem regras de arquivos no code-behind. |

## Configuração

`Environment.SpecialFolder.LocalApplicationData` resolve a pasta
`Workdir`, sem caminhos de máquina fixos:

- `settings.json`: workspace, compatível com a Sprint 01.
- `templates.json`: nome, destino relativo, subdiretórios, padrão temporal e modo de criação opcional.
- `organization.json`: padrão de nomenclatura e caminho temporário relativo associado ao workspace.

Arquivos ausentes usam o estado inicial sem criar conteúdo automaticamente.
Configurações inválidas produzem feedback textual. Templates inválidos são
preservados e precisam de correção no JSON antes de novas edições. As preferências
podem ser regravadas por ação explícita na tela. A substituição de JSON e a limpeza
de temporários próprios ocorrem somente na pasta local de configuração.

## Diretórios e limites

O template exige um destino relativo e aceita até 200 subdiretórios textuais.
Sem campos novos, preserva o contrato anterior: com agrupamento mensal,
`destino/AAAA-MM`; sem agrupamento, `destino`. O campo opcional `TemporalPattern`
aceita apenas `{year}`, `{month}`, `{month_name}` e `{date}`. Vazio desativa o período;
ausente usa `Monthly`. `MonthCulture` controla o idioma dos meses. `DailyDirectory`
define a subpasta diária, também relativa e validada, antes de `AAAA-MM-DD`.
Os subdiretórios do template são aplicados apenas no plano mensal/contextual.
O plano diário inclui somente seus ancestrais e o destino do dia; pastas históricas
preexistentes permanecem intactas, sem migração ou remoção.
A prévia expande todos os pais necessários, elimina duplicados e limita o plano
a 2.000 diretórios. Criar estruturas revalida o plano e preserva diretórios existentes.
Não há rollback destrutivo: em falha intermediária, pastas já criadas permanecem.

`CreationMode` opcional aceita `MONTHLY`, `DAILY_ON_DEMAND` e `DAILY_FULL_MONTH`.
Ausente/nulo mantém a operação mensal/diária escolhida pelo usuário, inicialmente
diária como no fluxo anterior. Carregar não altera o JSON. Novos templates começam
com `MONTHLY` no editor; o modo só é persistido ao salvar explicitamente.
O modo determina a operação; `Monthly` continua sendo a compatibilidade do padrão
de caminhos quando `TemporalPattern` está ausente, sem mudar sua semântica anterior.

O mês completo usa `DateTime.DaysInMonth` e gera cada dia corrido, pelo mesmo
resolvedor `TemporalPaths.Context` da criação sob demanda e de Abrir pasta do dia.
Nenhum subdiretório mensal é replicado nos dias. A prévia observa cada caminho
relativo e distingue o estado existente; a execução revalida todo o plano.

`DirectoryCreationResult` carrega listas de criados/preservados, caminho de falha
e erro. `CreateDirectoryW` fornece o resultado atômico de cada criação, evitando
contagens baseadas somente no estado da prévia ou em teste de existência seguido
de criação. Um caminho existente só é contado após a verificação da barreira.
Ancestrais são expandidos e deduplicados antes da contagem; a raiz não entra nela.
`DirectoryCreationException` mantém o resultado parcial e continua sendo
`IOException`, preservando o tratamento anterior. O viewmodel mostra esse resultado
inline, sem novo pop-up; a confirmação explícita anterior à escrita permanece.

Caminhos absolutos, travessia, componentes vazios, nomes reservados e fluxos
alternativos com `:` são rejeitados nos campos relativos. A navegação lista
apenas um nível, sob demanda. Nenhuma listagem acontece na inicialização.
A origem de cópia pode estar fora do workspace quando selecionada explicitamente;
o destino e a navegação interna permanecem dentro dele.

As áreas Explorar e Temporário atualizam somente o nível atual ao serem acessadas,
com atualização manual preservada. Locks do Office `~$` são apenas ocultados.

A barreira abre os ancestrais com `CreateFileW`, sem seguir reparse points e sem
compartilhar exclusão. Acesso de leitura de dados/metadados mantém o bloqueio de
renomeação durante a operação. `GetFileInformationByHandleEx` identifica tags:
links simbólicos, junctions e outros redirecionamentos são recusados.
O uso de Win32 se restringe a essa validação e à criação com resultado atômico,
sem biblioteca adicional.
Os handles são descartados ao finalizar a operação. `OPEN_NO_RECALL` é usado
nas aberturas de validação/metadados. Uma classificação compartilhada distingue
Local, Cloud, Junction, SymbolicLink e Unknown; somente a família Cloud Files
conhecida é aceita como placeholder, sem liberar redirecionamentos.

Metadados de placeholders conhecidos podem ser listados, inclusive tamanho,
sem leitura de streams. Offline, RecallOnOpen e RecallOnDataAccess indicam conteúdo
online. O padrão da API de cópia continua local; o fluxo simplificado permite
Cloud Files online, avisa na prévia e só abre o stream após Salvar cópia. Abrir
um arquivo online exige confirmação específica. Arquivo Offline sem tag conhecida
continua bloqueado. O download é realizado pelo provedor do Windows, sujeito à
sua disponibilidade. Não há cliente de rede próprio ou watchers. A pesquisa da
Sprint 03 faz varredura recursiva exclusivamente por comando explícito.
A validação consulta
metadados dos ancestrais necessários, inclusive acima do workspace.

## Salvamento assistido

Hoje inicia com data, contextos e pastas existentes; formulários só aparecem por
ação explícita. Editar dados revalida automaticamente o plano de cópia por metadados.
Um nome manual é preservado, até restauração autorizada da sugestão. A ação única
Salvar cópia exige plano válido e o reconstrói antes de chamar o serviço, que o
revalida novamente imediatamente antes da escrita. Não há confirmação redundante
da cópia. Criação de diretórios mantém prévia e confirmação. Conflitos só sugerem
revisões; a edição atualiza automaticamente a prévia. Comandos explícitos antigos
permanecem disponíveis para compatibilidade com os testes anteriores, sem botões
no novo fluxo.

O padrão inicial é `{date}_{subject}_{description}`; a data é ISO 8601 e vem do
contexto selecionado. A extensão original é anexada, sem normalização de caixa.
A sugestão normaliza acentos e caracteres incompatíveis. O nome editado passa pela
validação Windows e precisa manter a mesma extensão. A edição não normaliza
silenciosamente o nome digitado.

A origem fica aberta para leitura sem compartilhamento de escrita/exclusão.
A cópia usa um buffer de 128 KiB e hash incremental, com memória independente do
tamanho do arquivo. Um arquivo exclusivo `.workdir-<GUID>.partial` é gravado no
destino. Após flush, tamanho e SHA-256 são verificados; somente então esse arquivo
interno recebe o nome final, sem sobrescrita. Nenhum documento original é movido
ou apagado. Em falhas, parciais permanecem para inspeção manual.

A cópia roda em uma tarefa sob demanda, mantendo a interface responsiva. Controles
e atalhos de alteração do workspace ficam bloqueados durante a cópia, assim como
o fechamento normal da janela. Não há cancelamento no meio da cópia.
Configuração, listagem e criação de diretórios são síncronas; caminhos lentos ou
pastas muito grandes podem atrasar a resposta. Não há tarefas periódicas.

## Pesquisa e diário (Sprint 03)

O percurso da pesquisa usa uma pilha de diretórios e leases de WorkspaceBoundary
em cada nível e item. Não atravessa links, junctions, reparse points desconhecidos
ou diretórios online. Um item inacessível é contabilizado sem interromper os demais.
O escopo inicial inválido/inacessível é rejeitado. Nome, extensão e modificação
usam metadados. Tags exigem todas as tags informadas, sem distinguir caixa; somente
Markdown UTF-8 local até 2 MiB é lido, sem catálogo. O resultado limita-se a 5000
itens e informa truncamento. Não há cache permanente ou indexação documental.
Cancelamento é verificado por item e antes da publicação; troca de workspace
cancela a consulta. ObservableCollections são atualizadas no dispatcher WPF.

`WorkspaceBoundary.OpenLocalRead` abre com OPEN_REPARSE_POINT e OPEN_NO_RECALL,
sem compartilhar escrita/exclusão, valida atributos/tag do próprio handle antes
de ler e rejeita arquivos online. A mesma política serve à consulta do diário.
Arquivos maiores, codificações inválidas e indisponibilidade recebem feedback;
na pesquisa por tags são contabilizados como ignorados.

`JournalService` resolve contexto/data por `TemporalPaths.Context`, recusa MONTHLY
e preserva a compatibilidade diária legada. DAILY_FULL_MONTH não dispara geração
mensal ao salvar diário: somente o caminho do registro selecionado é necessário.
Consulta não escreve. O viewmodel conserva snapshot, conteúdo e SHA-256 da leitura;
se os seletores divergirem do snapshot, salvar exige consulta do novo destino.
Antes de trocar a edição por outra consulta, workspace ou fechamento, há confirmação
de descarte. O editor simples contém o Markdown completo, incluindo as tags.

Salvar recusa conteúdo vazio e apenas o esqueleto sem atividade/observação/tag.
Criação de pasta diária é confirmada e delegada a DirectoryService. Um parcial
exclusivo recebe UTF-8 e flush antes da publicação. Registro novo usa Move sem
sobrescrita. Atualização verifica a versão antes e depois do staging, usa Replace
atômico com backup exclusivo `.workdir-<GUID>.previous.md` e verifica os bytes do
backup. Conflitos conhecidos impedem publicação e mantêm a edição; uma mudança
externa na janela mínima entre a última verificação e Replace é preservada no
backup e reportada para reconciliação manual, sem rollback automático destrutivo.
Falhas mantêm o anterior e, se presente, o parcial. Backups não são removidos.
Não há merge automático nem promessa de exclusão mútua com editores externos.

O parser interno tem vocabulário fechado e não executa processos/scripts.
A barra chama as mesmas propriedades e comandos usados pelos controles existentes.
Não há atalhos globais, timers, serviços, banco de dados ou dependências adicionais.

## Testes

Executável de testes sem pacotes, iniciado com `dotnet run`, usando arquivos
fictícios e um diretório temporário exclusivo por execução. A suíte original foi
preservada. A extensão cobre persistência, planos, nomenclatura, limites,
junctions reais, ACLs temporárias, bloqueios de arquivo, integridade e originais.

Os testes de interface usam STA e dispatcher WPF, conferem bindings, navegação das
sete áreas e renderização das quatro colunas dos metadados originais. Capturas ficam em
`artifacts/`, ignorado pelo Git. Confirmações e seleção de origem usam adaptadores
simulados; a experiência dos diálogos nativos e aplicativos padrão exige homologação
manual em Windows. Não há dependência de documentos reais ou do OneDrive nos testes.
O smoke adicional cobre formulários sob demanda e eventos WPF de duplo clique nas
duas listas. Compatibilidade JSON, nomes manuais, padrões temporais, seleção de
pastas, conflitos e política de tags Cloud Files têm cobertura adicional.
