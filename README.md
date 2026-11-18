# Workdir

Ferramenta desktop pessoal para produtividade e organização documental. Genérica,
local e offline, com o sistema de arquivos como fonte de verdade, sem banco de dados
ou telemetria. A Sprint 02 acrescenta templates, organização de diretórios,
exploração e salvamento assistido por cópia. A adequação 02.1 simplifica a operação
e distingue placeholders Cloud Files de redirecionamentos inseguros.
A Sprint 02.2 acrescenta modos de geração temporal e resultado efetivo de criação.
A Sprint 03 (v0.3.0) acrescenta Pesquisa, Diário Markdown, tags e comandos internos.

## Requisitos e execução

Windows x64 e .NET SDK 10.0.404 (ou patch compatível, conforme `global.json`),
incluindo suporte WPF. Nenhum pacote NuGet externo é necessário.

```powershell
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
dotnet build Workdir.sln --configuration Release
dotnet run --project src/Workdir --configuration Release --no-build
```

O comando acima usa o runtime encontrado pelo SDK. Se o .NET estiver instalado
somente na pasta local do usuário, abrir o `.exe` diretamente pode exigir definir
`DOTNET_ROOT` para a pasta que contém `dotnet.exe`. O executável desta sprint
depende do runtime; o pacote self-contained será entregue futuramente.

Selecione um diretório existente pelo botão **Selecionar workspace** ou `Ctrl+O`.
`F5`/Recarregar relê a configuração e verifica a existência do diretório.
`Tab`, `Shift+Tab`, `Enter` e `Espaço` permitem navegar e acionar os controles.
O caminho exibido pode ser selecionado e copiado.

## Organização de arquivos

1. Em **Templates**, use Novo template, informe nome, destino relativo e uma
   subpasta por linha. Escolha o destino visualmente ou informe um caminho relativo.
   Configure o padrão temporal, idioma dos meses e subpasta diária, se desejado.
   Selecione o modo: `MONTHLY`, `DAILY_ON_DEMAND` ou `DAILY_FULL_MONTH`.
   Salvar um template não cria nem reorganiza pastas existentes.
2. **Hoje** exibe a data atual, contextos e pastas relevantes existentes. Use
   **Criar estrutura** para exibir o formulário. `MONTHLY` e `DAILY_FULL_MONTH`
   pedem ano/mês (`AAAA-MM`); `DAILY_ON_DEMAND` pede data (`AAAA-MM-DD`). Use a ação
   única Prévia e depois Criar diretórios. A prévia e a confirmação mostram caminhos
   relativos, incluindo pais necessários, com `[EXISTE]` ou `[CRIAR]`.
   Pastas existentes são preservadas.
   Com padrão temporal vazio, a prévia mensal usa o destino base. A diária acrescenta
   somente a data solicitada em `DAILY_ON_DEMAND`. `DAILY_FULL_MONTH` cria todos
   os dias corridos do mês, inclusive finais de semana e feriados, respeitando
   anos bissextos. Subdiretórios do template são aplicados somente em `MONTHLY`,
   nunca replicados nos dias.
3. **Explorar** carrega o diretório atual ao entrar na área; Ir/atualizar mantém
   a atualização manual. Abra itens com duplo clique ou Abrir seleção;
   Anterior percorre o histórico e Pasta acima
   sobe um nível. Arquivos abrem no aplicativo padrão; Abrir no Explorador usa
   a pasta atual. Usar pasta como destino prepara o destino do salvamento em Hoje.
4. Em **Configurações**, informe um subdiretório temporário existente dentro do
   workspace e salve; há também seletor visual. Ele fica associado ao workspace
   atual. Vazio desativa a área. **Temporário** carrega ao entrar; duplo clique
   seleciona a origem e abre o formulário de salvamento em Hoje.
5. Em **Hoje**, use **Adicionar arquivo** para selecionar uma origem. O formulário
   aparece somente quando solicitado. Escolha um destino existente (vazio = raiz),
   data, assunto e descrição opcional. O nome sugerido e a prévia são atualizados
   automaticamente. Use somente **Salvar cópia**, habilitado para dados válidos.
   Não há segunda confirmação para salvar. Uma edição manual do nome permanece
   intacta; **Restaurar nome sugerido** autoriza substituí-la pela sugestão atual.

O padrão temporal aceita somente `{year}`, `{month}`, `{month_name}` e `{date}`.
Exemplos: `{year}/{month}`, `{year}/{year}-{month}` e
`{year}/Fechamento-{month_name}`. O idioma usa um identificador como `pt-BR`, `en-US`
ou `es-ES`. A subpasta diária é relativa ao período e recebe a data ISO ao final,
por exemplo `Diario/2026-11-18`. Ela também aceita os mesmos quatro tokens.
Templates JSON antigos continuam funcionando: `Monthly: true` equivale a
`{year}-{month}`; `false`, a nenhum período. Nenhuma pasta física é migrada.
O novo campo `CreationMode` é opcional. Ausente ou nulo mantém a escolha anterior
mensal/diária na tela Hoje, inicialmente diária como antes. O item LEGADO no
seletor preserva esse estado; só escolher um dos três modos e salvar o template
fixa seu comportamento. Nenhum modo é gravado automaticamente ao carregar JSON.

O resultado da criação aparece na própria tela: `[OK]` com quantidade criada,
estrutura já existente ou criados/preservados. A contagem inclui todos os caminhos
únicos do plano sob o workspace, inclusive pais, sem contar a raiz do workspace.
Uma falha parcial exibe `[ERROR]`, os diretórios já criados e a falha encontrada;
essas pastas permanecem, sem rollback destrutivo. Não há pop-up adicional de resultado.

O padrão inicial é `{date}_{subject}_{description}`; o resultado inclui a extensão
original. Acentos e caracteres incompatíveis são normalizados na sugestão. Nomes
editados precisam manter a extensão original, inclusive sua caixa. Conflitos
recebem sugestões como `_R02`; ao editar o nome, a prévia se atualiza. O padrão
pode ser alterado em Configurações, sem alterar o código. `{date}` e `{subject}`
são obrigatórios; `{description}` é opcional. Os tokens não incluem a extensão.

Cada edição relevante revalida a prévia; nome manual não é sobrescrito. Uma
confirmação adicional precede somente a criação de diretórios. A cópia mantém a
origem e valida tamanho e SHA-256 antes de
publicar o nome final. Nenhum documento existente é sobrescrito, movido ou excluído.
Em falhas após o início da gravação, um `.workdir-*.partial` pode permanecer no
destino; o aplicativo informa o caminho e não remove esse arquivo automaticamente.

As configurações ficam em `%LOCALAPPDATA%\Workdir\`: `settings.json` (workspace),
`templates.json` e `organization.json` (nomenclatura e temporário). JSON inválido
recebe feedback textual e é preservado. Templates corrompidos precisam ser
corrigidos nesse arquivo antes de novas edições; preferências podem ser salvas
explicitamente pela tela. F5 relê o workspace e limpa o estado de navegação/cópia;
Recarregar JSON local relê templates e preferências. Não há varredura na abertura.

As listas mostram tamanhos em B, KB, MB e GB e nomes truncados com nome completo
no tooltip. Arquivos de bloqueio do Office iniciados por `~$` são ocultados,
sem exclusão. Não há varredura recursiva ao entrar nas áreas.

Links simbólicos, junctions e tags reparse desconhecidas são bloqueados. Placeholders
Cloud Files conhecidos exibem metadados e disponibilidade sem leitura de conteúdo.
Quando a origem está online, a prévia avisa que **Salvar cópia** autoriza o download
pelo Windows; ao abrir um arquivo online há confirmação específica. Falhas do
provedor recebem feedback e a origem permanece preservada. A aplicação não faz
download próprio. Tags antigas/desconhecidas permanecem bloqueadas. Veja as
limitações no [relatório da Sprint 02.1](docs/sprint-02-1-result.md).

## Pesquisa, diário e comandos

**Pesquisa** percorre o diretório relativo informado (vazio = workspace) somente
após Pesquisar ou `buscar <termo>`. Combine nome parcial, extensão, datas de
modificação inclusivas (`AAAA-MM-DD`) e tags (`#analise #relatorio`, todas exigidas).
Usar contexto copia o destino do contexto selecionado em Hoje. A execução é
assíncrona e cancelável. Resultados mostram caminhos relativos; duplo clique/Abrir
seleção usa o aplicativo padrão, e Abrir diretório abre a pasta correspondente.
Não há índice, watcher, leitura Office/PDF ou banco de dados. Somente a busca por
tags lê Markdown UTF-8 local até 2 MiB. Arquivos online permanecem somente como
metadados; pastas online não são percorridas. Falhas de acesso, links e itens
ignorados aparecem na contagem. O limite é de 5000 resultados; refine os filtros.

Em **Diário**, selecione um contexto diário e uma data, depois Consultar/recarregar.
Dia anterior/Próximo dia consultam datas vizinhas. Nenhuma consulta cria pastas.
MONTHLY é recusado; DAILY_ON_DEMAND e DAILY_FULL_MONTH usam o mesmo resolvedor
temporal existente. Templates legados preservam seu caminho diário anterior.
O diário salva somente o dia solicitado, sem disparar geração do mês completo.
O botão Registro diário em Hoje abre a consulta de hoje para o contexto selecionado.

Novo registro prepara `resumo.md` no editor textual com data e seções Atividades,
Observações e Tags. Preencha o conteúdo e use Salvar resumo explicitamente.
Tags são editadas diretamente no Markdown, sem catálogo separado. Se a pasta
diária não existir, o aplicativo pede confirmação antes de criá-la. O resumo
carregado e os arquivos associados são exibidos abaixo dos seletores. Se alterar
data/contexto, consulte o novo dia antes de salvar. Edições pendentes exigem
confirmação de descarte ao recarregar, navegar, trocar workspace ou fechar.

O diário detecta alterações externas por SHA-256 e mantém o texto editado ao
informar conflito. Copie/reconcilie esse texto antes de autorizar a recarga.
Gravações usam um parcial com flush e publicação atômica; atualizações preservam
os bytes anteriores em `.workdir-<GUID>.previous.md` na pasta diária. Backups e
parciais de falha ficam disponíveis para recuperação manual, sem remoção automática.
Uma alteração externa no intervalo mínimo da publicação é detectada no backup,
preservada nele e informada como conflito, exigindo reconciliação manual. Markdown
online deve ser disponibilizado localmente pelo usuário antes da consulta/edição.

A barra inferior aceita `hoje`, `explorar`, `templates`, `temp`, `buscar <termo>`,
`diario`, `dia <AAAA-MM-DD>` e `ajuda`. Use Enter ou Executar; Ajuda lista a sintaxe.
Os comandos reutilizam a navegação e as ações da interface. `dia` consulta a data
no contexto escolhido no Diário. Comandos inválidos mostram feedback textual.
Não há shell, scripts, automação ou atalhos globais; os recursos têm acesso por mouse.

## Testes

```powershell
dotnet run --project tests/Workdir.Tests --configuration Release --no-build
git diff --check
```

O projeto de testes é um executável sem dependências externas, com código de saída
0 no sucesso e 1 na falha. **`dotnet test` não executa esta suíte.** Os testes usam
somente dados fictícios sob uma pasta temporária exclusiva e abrem brevemente uma
janela WPF; precisam de sessão Windows com desktop disponível.
Os novos testes também usam ACLs e junctions exclusivamente em suas pastas
temporárias. Capturas da interface são gravadas em `artifacts/`, ignorado pelo Git.

## Documentação

- [Produto e limites](docs/product.md)
- [Arquitetura](docs/architecture.md)
- [Roadmap de quatro sprints](docs/roadmap.md)
- [Resultado e evidências da Sprint 01](docs/sprint-01-result.md)
- [Resultado e evidências da Sprint 02](docs/sprint-02-result.md)
- [Resultado e evidências da Sprint 02.1](docs/sprint-02-1-result.md)
- [Resultado e evidências da Sprint 02.2](docs/sprint-02-2-result.md)
- [Resultado e evidências da Sprint 03](docs/sprint-03-result.md)

Produtividade avançada (to-do, recorrências, widget e gráficos) permanece no backlog pós-MVP.
Distribuição self-contained Windows x64 será tratada na Sprint 04.
