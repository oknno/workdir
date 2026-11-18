# Sprint 03 — produtividade

Data: 2026-11-18. Versão: **v0.3.0**. Branch: `feat/workdir-productivity`.

## Baseline verificada

- Árvore de trabalho inicialmente limpa, branch correta e versão v0.2.2.
- Suíte anterior: **139/139 testes aprovados**, incluindo smoke WPF.
- Build Release: **0 avisos e 0 erros**, com SDK local .NET 10.0.404.
- A primeira tentativa no sandbox não conseguiu concluir o MSBuild paralelo e
  bloqueou a preparação de ACLs em três testes. A validação autorizada fora dele
  confirmou a baseline completa. O build final também funciona no sandbox com
  `-m:1 -nodeReuse:false`; os testes de ACL precisam da execução autorizada.
- A homologação anterior no OneDrive real foi recebida como baseline. Esta sprint
  não repetiu operações sobre documentos reais; toda validação nova usa dados
  fictícios em diretórios temporários exclusivos.

## Entrega

**Pesquisa:** nova aba com nome completo/parcial, extensão, intervalo inclusivo
de modificação, diretório/contexto e tags. Varredura explícita, assíncrona e
cancelável; feedback textual; resultados compactos com caminhos relativos;
abertura pelo aplicativo padrão e abertura do diretório correspondente.
Nenhuma indexação Office/PDF, banco, serviço ou índice persistente.

**Diário:** nova aba com contexto, data, consulta, novo registro, editor textual,
salvamento explícito e arquivos associados. Dia anterior/próximo e campo ISO
substituem um calendário visual. Hoje tem acesso rápido ao registro diário.
Arquivo `resumo.md` com cabeçalho da data e seções Atividades, Observações e Tags.
Não há criação por navegação, nem salvamento do esqueleto vazio.

**Tags:** convenção `#analise #relatorio #planejamento`, editável no Markdown.
Pesquisa sem distinguir caixa, exigindo todas as tags informadas e respeitando
limites de palavra. Nenhum catálogo independente.

**Comandos:** barra com Enter, Executar e Ajuda. Vocabulário fechado: `hoje`,
`explorar`, `templates`, `temp`, `buscar <termo>`, `diario`, `dia <AAAA-MM-DD>`
e `ajuda`. Reutiliza navegação, consulta e pesquisa da interface; argumentos
inválidos recebem feedback. Todos os recursos permanecem acessíveis por mouse.
As cinco abas anteriores permanecem na mesma ordem; somente Pesquisa e Diário
foram acrescentadas. Interface escura, monoespaçada e compacta preservada.

## Decisões e segurança

- C#/.NET 10/WPF, composição manual e MVVM simplificado preservados. Serviços
  pequenos para pesquisa, diário, tags e parser; integração no viewmodel parcial.
  Sem dependências adicionais, banco, telemetria ou comunicação externa própria.
- `TemporalPaths.Context` continua sendo o resolvedor. MONTHLY é recusado;
  DAILY_ON_DEMAND e DAILY_FULL_MONTH usam o caminho diário existente. Salvar um
  diário em DAILY_FULL_MONTH cria somente os pais do dia selecionado, após
  confirmação, sem executar geração mensal. Templates legados mantêm a resolução
  diária anterior, sem regravação JSON ou migração física.
- WorkspaceBoundary valida escopo, ancestrais e itens. Links, junctions e reparse
  points desconhecidos são bloqueados. Pastas online não são percorridas.
- Metadados são suficientes para nome/extensão/data. Apenas filtros de tags leem
  Markdown UTF-8 local, até 2 MiB. `OpenLocalRead` usa OPEN_NO_RECALL e
  OPEN_REPARSE_POINT, valida o próprio handle e não compartilha escrita/exclusão.
  Diário online exige disponibilização local pelo usuário; abrir um resultado
  online mantém a confirmação já existente para ação explícita do Windows.
- Pesquisa verifica cancelamento por item e antes de publicar resultados no
  dispatcher WPF. Troca de workspace cancela e descarta resultados anteriores.
- Diário guarda SHA-256 da revisão carregada. Divergências externas, criação por
  terceiro ou exclusão impedem salvamento sobre uma revisão obsoleta. O texto do
  editor é mantido. Consulta, navegação, troca de workspace e fechamento pedem
  confirmação antes de descartar edição pendente. Mudança dos seletores exige
  consulta do novo destino antes de salvar.
- Gravação usa parcial exclusivo, flush e publicação atômica. Registro novo nunca
  sobrescreve. Atualização verifica a revisão novamente após staging e preserva
  os bytes anteriores em `.workdir-<GUID>.previous.md`; o backup é verificado.
  Nenhum backup/parcial é removido automaticamente. Falhas não truncam o resumo
  anterior e informam o caminho do parcial, caso exista.

## Validação e evidências

- **183/183 testes aprovados**: os 139 cenários anteriores e 44 novos.
  A asserção do smoke anterior passou de cinco para sete abas, preservando seus
  controles, navegação e demais verificações.
- Cobertura nova: filtros, tags Unicode/caixa/prefixos, cancelamento, mudança de
  workspace, travessia e caminhos absolutos, junction real, Markdown offline,
  tamanho e UTF-8 inválido; consulta sem escrita, modos temporais, registro vazio,
  confirmação/cancelamento, edições, backup, conflitos externos/criação/exclusão,
  arquivo bloqueado, falha na publicação e proteção de edição pendente.
- Parser testado com comandos válidos, datas bissextas e entradas inválidas,
  incluindo tentativas de shell. Integração cobre navegação, pesquisa e consulta.
- **Build Release aprovado: 0 avisos e 0 erros.**
- **Smoke WPF aprovado:** sete abas, editor e bindings, pesquisa com resultados
  publicados no dispatcher, feedback de sucesso, botões e capturas das duas abas.
  Inspeção visual das capturas concluída. A inspeção inicial revelou publicação
  fora do dispatcher no host de testes; correção e asserção de sucesso incluídas.
- **`git diff --check` aprovado.**

Evidências locais, ignoradas pelo Git:

- `artifacts/sprint-03-tests.log`: saída completa da suíte, sem documentos reais.
- `artifacts/sprint-03-build.log`: saída do build Release final.
- `artifacts/sprint-03-tab-5.png`: Pesquisa, com resultados e feedback de sucesso.
- `artifacts/sprint-03-tab-6.png`: Diário, contexto, Markdown e arquivos associados.

Comandos de reprodução em PowerShell:

```powershell
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
& "$env:LOCALAPPDATA\dotnet\dotnet.exe" build Workdir.sln --configuration Release --no-restore -m:1 -nodeReuse:false
& "$env:LOCALAPPDATA\dotnet\dotnet.exe" run --project tests/Workdir.Tests --configuration Release --no-build
git diff --check
```

## Limitações

- Limite de 5000 resultados por pesquisa; truncamento exige refinar filtros.
  Falhas de acesso, redirecionamentos, pastas online e Markdown não elegível são
  contabilizados. Leitura de tags limitada a Markdown UTF-8 local até 2 MiB.
- Cancelamento cooperativo entre itens; não interrompe uma chamada nativa do
  sistema de arquivos já em andamento. Não há varredura periódica nem watcher.
- Edição do diário e listagem de seus arquivos são síncronas e sob demanda.
  Diretórios muito grandes ou armazenamento lento podem atrasar essa consulta.
- Não há merge automático nem exclusão mútua com editores externos. Se outro
  editor alterar o arquivo na janela mínima entre a última verificação e a
  substituição atômica, a versão externa fica preservada no backup e é reportada
  como conflito para reconciliação manual. Nesse caso, a publicação já ocorreu;
  não há rollback automático que possa destruir uma terceira edição.
- Backups/parciais permanecem visíveis e disponíveis para recuperação e limpeza
  manual. Não há catálogo, retenção automática ou alteração de outros documentos.
- Abertura real em aplicativos padrão, diálogos nativos e comportamento de um
  provedor OneDrive em diferentes estados de sincronização requerem homologação
  manual. Os testes usam adaptadores, arquivos fictícios/offline e política Cloud
  Files da suíte existente, sem operar sobre o OneDrive real.

Nenhum commit, push, merge, instalador ou publicação foi executado. Sprint 04 não
foi iniciada. To-do, recorrências, widget, gráficos e Codex Monitor permanecem
fora da entrega, no backlog pós-MVP; inteligência artificial não foi adicionada.
