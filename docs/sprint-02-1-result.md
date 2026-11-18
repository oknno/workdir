# Sprint 02.1 — Simplificação operacional

Data: 2026-11-18. Versão: 0.2.1.
Branch: `feat/workdir-file-organization`. Último commit preservado: `beb588f`.

## Resultado executivo

Adequação pontual sobre a implementação não commitada da Sprint 02, preservando
a aplicação WPF única, os serviços existentes e os 88 testes anteriores.
Hoje passou a apresentar contexto e ações rápidas. O salvamento passou a ter
sugestão e prévia automáticas, nome manual protegido e uma única ação de escrita.
Templates temporais, seletores e exploração receberam os ajustes solicitados.

**118/118 testes aprovados: 110 preservados + 8 regressões da correção diária.**
**Build Release aprovado: 0 avisos, 0 erros.**
Smoke WPF e verificação de whitespace aprovados. Sem commit, push, merge ou publicação.

## Alterações e evidências por requisito

| Requisito | Resultado |
| --- | --- |
| UX01 — Hoje | Data atual, contextos derivados dos templates, pastas base/período/dia existentes e ações Adicionar arquivo, Criar estrutura e Abrir pasta do dia. Formulários aparecem sob demanda. Sem varredura recursiva. |
| UX02 — Salvamento | Nome sugerido e caminho final revalidados ao editar origem, destino, data, assunto, descrição ou nome. Salvar cópia só habilita com plano válido, sem segunda confirmação. Edição manual é preservada até Restaurar nome sugerido. |
| UX03 — Temporal | Quatro tokens, idioma configurável e subpasta diária. JSON anterior mantém seus caminhos. Nenhuma migração, renomeação ou reorganização física. Criação mantém prévia e confirmação. |
| UX04 — Seletores | Seleção visual de destino do template, cópia e temporário, com edição textual preservada e validação do workspace após escolher a pasta. |
| UX05–UX08 — Exploração | Atualização do nível atual ao entrar em Explorar/Temporário; atualização manual; duplo clique; B/KB/MB/GB; nomes truncados com tooltip; locks Office `~$` ocultos, sem exclusão. |
| SEC01 — OneDrive | Classificação compartilhada de Local, Cloud, Junction, SymbolicLink e Unknown. Placeholders conhecidos podem ter metadados listados; redirecionamentos e tags desconhecidas permanecem bloqueados. |
| SEC02 — Revisão focada | Inspeção dos acessos, persistência, cópia e fontes; nenhuma rede própria, telemetria, credencial ou caminho corporativo encontrado. Sem elevação administrativa no produto. |

O teste WPF aciona eventos de duplo clique nas listas: em Explorar entra na
subpasta; em Temporário seleciona a origem e retorna ao formulário em Hoje.
Os comandos antigos de sugestão/prévia/confirmação continuam disponíveis para os
testes existentes, mas não aparecem como etapas obrigatórias na interface nova.

## Compatibilidade e configuração temporal

Campos opcionais adicionados ao template:

- `TemporalPattern`: caminho relativo com `{year}`, `{month}`, `{month_name}` e `{date}`.
- `MonthCulture`: identificador de idioma/cultura, padrão `pt-BR`.
- `DailyDirectory`: subpasta relativa, vazia por padrão; aceita os mesmos tokens.

Exemplos: `{year}/{month}`, `{year}/{year}-{month}`,
`{year}/Fechamento-{month_name}`. Para nomes em inglês, usar `en-US`.
A pasta diária fica em `destino/período/subpasta/AAAA-MM-DD`.

Se `TemporalPattern` estiver ausente/nulo, aplica-se exatamente a regra anterior:
`Monthly: true` usa `{year}-{month}` e `false` não acrescenta período.
Um padrão explicitamente vazio desativa o período. Salvar/editar o JSON não
modifica pastas existentes; somente a criação confirmada escreve diretórios.
Tokens desconhecidos, caminhos absolutos, travessia e componentes reservados
são rejeitados. Não há linguagem genérica, execução de expressões ou scripts.

Os arquivos pessoais existentes `settings.json`, `templates.json` e
`organization.json` foram verificados em leitura: os três contêm JSON legível.
Nenhum valor pessoal foi exibido, copiado para fixtures ou alterado. Essa leitura
confere a sintaxe; a compatibilidade funcional foi testada separadamente com JSON
legado fictício, carregado pelo serviço e usado para gerar os caminhos esperados.

## Decisões de segurança e OneDrive

A classificação foi centralizada na barreira existente, sem relaxar seus limites.
Somente tags da família `IO_REPARSE_TAG_CLOUD`/variantes são tratadas como Cloud
Files; mount points/junctions, symlinks e outras tags permanecem bloqueados.
Os identificadores seguem a documentação Microsoft de
[reparse tags](https://learn.microsoft.com/en-us/windows/win32/fileio/reparse-point-tags)
e a tabela normativa
[MS-FSCC](https://learn.microsoft.com/en-us/openspecs/windows_protocols/ms-fscc/c8e77b37-3909-4fe6-a4ea-2b9d423b1ee4).

As consultas de metadados usam handles sem seguir reparse points, com
`OPEN_NO_RECALL`. A barreira continua mantendo ancestrais abertos sem compartilhar
exclusão durante a operação. Os atributos Offline/Recall indicam necessidade de
conteúdo remoto; seus significados estão documentados nas
[constantes de atributos](https://learn.microsoft.com/en-us/windows/win32/fileio/file-attribute-constants)
e nas opções de
[CreateFileW](https://learn.microsoft.com/en-us/windows/win32/api/fileapi/nf-fileapi-createfilew).

Listagem, prévias automáticas e sugestões não abrem streams de conteúdo.
Uma origem Cloud Files conhecida e online recebe aviso na prévia: clicar em
Salvar cópia autoriza o Windows a obter o conteúdo. Abrir um arquivo online pelo
aplicativo padrão tem confirmação específica. Somente depois dessa ação o stream
ou shell é acionado. O Workdir não possui cliente HTTP nem autenticação do provedor.
Falhas de disponibilidade ou permissão geram feedback; a origem é preservada.
Um arquivo marcado Offline sem tag Cloud Files conhecida continua bloqueado,
mesmo se a operação indicar autorização online.

O caminho final é reconstruído antes do salvamento e revalidado pelo serviço
imediatamente antes da escrita. `CreateNew`, SHA-256/tamanho e publicação final
sem sobrescrita permanecem. O nome manual nunca é substituído por alteração de
data, assunto ou descrição; uma extensão incompatível apenas invalida o plano.

## Revisão focada SEC02

| Ponto revisado | Evidência |
| --- | --- |
| Rede própria e telemetria | Sem bibliotecas/clientes de rede, SDK de analytics, timers ou endpoints próprios em src/tests. Os URIs XAML são namespaces. |
| Credenciais | Nenhum padrão de chave, senha, bearer ou segredo encontrado nas fontes. |
| Configuração pessoal | Somente no diretório local da aplicação; os três nomes JSON e artefatos estão ignorados pelo Git. Sem valores pessoais novos no código. |
| Caminhos e limites | Validação relativa, confinamento ao workspace, verificação dos ancestrais e bloqueio de travessia/ADS preservados. Seletores não aceitam destinos externos. |
| Reparse points | Classificação explícita, tags desconhecidas bloqueadas; testes de junctions anteriores preservados. |
| Originais e conflitos | Origem aberta para leitura, cópia em arquivo interno parcial, hash e publicação sem overwrite. Conflito surgido após a prévia foi testado. |
| Exclusão/movimentação | Nenhuma exclusão ou movimentação automática de documentos; apenas limpeza de temporários próprios de configuração e publicação do parcial interno da cópia já existentes. |
| Privilégios | Nenhuma solicitação de administrador, mudança de ACL no produto ou ampliação de permissões. A fixture anterior de ACL temporária continua restrita aos testes. |

A inspeção foi focada no escopo, sem frameworks de segurança novos ou auditoria
extensa. A verificação textual complementa a leitura do código; não constitui
garantia contra componentes do Windows, aplicativos padrão ou o provedor de nuvem.

## Validação executada

Ambiente: Windows, .NET SDK 10.0.404 já instalado em `%LOCALAPPDATA%\dotnet\`.
Comandos:

```powershell
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
dotnet build Workdir.sln --configuration Release --no-restore --disable-build-servers -m:1
dotnet run --project tests/Workdir.Tests --configuration Release --no-build
git diff --check
```

Build executado sem restauração nova, com um processo MSBuild e sem build servers.
O smoke WPF utiliza a autorização de execução desktop já usada nas sprints
anteriores; isso não eleva o processo a administrador. Nenhuma dependência foi
instalada nem permissão administrativa solicitada.

Saída final:

```text
Compilação com êxito.
    0 Aviso(s)
    0 Erro(s)
PASS S021 Nome manual preservado até autorização de restauração
PASS S021 Ação única salva sem segunda confirmação
PASS S021 Conflito posterior à prévia revalidado
PASS S021 Smoke WPF compacto e salvamento sob demanda
118/118 testes aprovados.
```

Os 22 testes da adequação original cobrem JSON legado, tokens/idioma/subpasta, rejeições temporais,
ausência de migração, política de tags Cloud Files, Offline não autorizado,
locks Office, unidades de tamanho, Hoje compacto, prévias sem escrita, nome
manual, salvamento único, conflitos posteriores, seletores e limites,
carregamento ao entrar, dados inválidos e smoke WPF com eventos de duplo clique.
Os 88 anteriores foram mantidos, incluindo SHA-256, originais, junctions, permissões
e arquivos bloqueados. Todas as escritas usam documentos fictícios em pastas
temporárias exclusivas. Capturas da interface ficam em `artifacts/`, ignorado.

Capturas geradas e inspecionadas:

- `artifacts/sprint-02-1-today.png`: Hoje sem formulários expostos.
- `artifacts/sprint-02-1-save.png`: formulário com prévia automática e ação única visível.

O diff rastreado e todos os arquivos novos foram conferidos quanto a whitespace,
sem staging. Não houve varredura de documentos reais para produzir evidências.

## Arquivos e arquitetura

Alterações pontuais em modelos de template/entrada/plano de cópia, serviços
DirectoryService, TemplateService, ExplorerService, CopyService, WorkspaceBoundary,
DesktopActions e comandos/viewmodel já existentes. Novos arquivos:
`Services/TemporalPaths.cs`, `ViewModels/OrganizationViewModel.Operational.cs`
(parte do mesmo viewmodel), `tests/Workdir.Tests/Sprint021Tests.cs` e este relatório.
Views e versão foram atualizadas, assim como README, produto, arquitetura e roadmap.
Nenhum novo projeto, framework, container, banco ou pacote foi introduzido.
Os relatórios das Sprints 01 e 02 permanecem como registros históricos.

## Limitações e homologação pendente

- O provedor OneDrive real e a hidratação não foram acionados nos testes. A
  classificação usa tags padronizadas e fixtures de metadados/política; sua
  integração com a versão instalada do provedor ainda exige homologação real.
- Tags antigas como `IO_REPARSE_TAG_ONEDRIVE`, ou outras não pertencentes à família
  Cloud Files reconhecida, permanecem bloqueadas. Não são consideradas seguras
  apenas por serem da Microsoft.
- A validação dos três JSON pessoais foi somente de leitura/sintaxe; não realizou
  operações nos destinos físicos configurados. Fixtures fictícias verificam o
  carregamento funcional antigo e novo.
- Diálogos nativos, abertura em aplicativos padrão/Explorador e interação física
  com mouse continuam sujeitos à homologação. O duplo clique foi validado com
  eventos WPF, não com automação física do dispositivo.
- Listagem e prévias consultam metadados de forma síncrona e limitada; diretórios
  muito grandes ou caminhos remotos lentos podem atrasar a interface. Não há
  varredura recursiva, monitoramento ou tarefas periódicas.
- A data mostrada é obtida ao atualizar as propriedades da tela; não há timer de
  virada de dia. O salvamento mantém a data escolhida pelo usuário.
- Mantêm-se as limitações anteriores de DPI, leitor de tela, cópia sem cancelamento
  intermediário, possíveis parciais após falha, caminhos longos e coordenação de
  múltiplas instâncias. Não há migração física de diretórios existentes.
- Distribuição, ícone e atalho continuam na Sprint 04. Pesquisa avançada, diário,
  tags e comandos internos da Sprint 03 não foram implementados.

## Correção funcional — separação mensal e diária

A homologação manual identificou que `DirectoryService.Preview` acrescentava os
subdiretórios do template ao destino tanto na criação mensal quanto na diária.
A correção limita essa expansão ao plano mensal/contextual. O plano diário contém
somente os ancestrais necessários, o caminho temporal, a subpasta diária configurada
quando existente e a data `AAAA-MM-DD`. A execução continua usando esse plano
validado, de forma idempotente.

Exemplo fictício: com destino `rotina`, período `{year}/{month}`, subdiretórios
`Entrada` e `Saida/Revisoes`, a criação mensal aplica essas subpastas em
`rotina/2028/03`. A diária cria `rotina/2028/03/2028-03-17` ou, com subpasta diária
`Diario`, `rotina/2028/03/Diario/2028-03-17`, sem replicar as subpastas mensais.

`DirectoryService.Preview` e `DayPath`, usado por `OpenDayCommand` (Abrir pasta do
dia), já compartilham `TemporalPaths.Context` com `daily: true`. Esse resolvedor foi
preservado; não foi criado um caminho alternativo para a abertura.

Os oito novos testes em `tests/Workdir.Tests/DailyStructureTests.cs` verificam,
para templates com e sem subpasta diária:

- Separação exata dos caminhos nas prévias mensal e diária, sem escrita na prévia.
- Execução real diária sem subpastas mensais e execução mensal mantendo essas subpastas.
- Repetição idempotente com arquivos e pastas manuais preexistentes intactos,
  inclusive subpastas com nomes mensais já presentes no dia e em datas históricas.
- Correspondência entre o destino diário criado e o caminho do dia exibido pelo
  viewmodel, ambos derivados do resolvedor compartilhado com a ação de abertura.

Build Release e suíte completa foram executados novamente pelos comandos acima:
**0 avisos, 0 erros; 118/118 aprovados; códigos de saída 0**.
`git diff --check` e a conferência individual dos arquivos novos foram aprovados.
Os 110 testes anteriores não foram alterados nem removidos.

Não houve alteração de interface, schema JSON, migração, renomeação, reorganização,
exclusão ou acesso a documentos reais. Estruturas históricas, inclusive aquelas
que já contenham subpastas dentro do dia, não são corrigidas ou removidas
automaticamente. A mudança se limita à geração de novos planos de criação.

## Git

Branch e último commit inalterados. As alterações acumuladas das Sprints 02 e 02.1
permanecem no working tree, sem staging. Configurações e capturas ignoradas.
Nenhum commit, push, merge ou publicação realizado.
