# Produto

Workdir é uma ferramenta desktop pessoal de produtividade e organização documental.
O primeiro cenário é a rotina profissional de um analista, sem regras de empresa,
departamento, CAPEX ou processos corporativos incorporadas ao produto.

## Princípios

- Simplicidade e baixo consumo de recursos.
- Operação local e offline; sistema de arquivos como fonte de verdade.
- Configuração JSON, registros em Markdown; sem banco de dados ou telemetria.
- Interface compacta, escura, monoespaçada, com estética de terminal e feedback textual.
- Dependências mínimas e nenhuma estrutura de governança desnecessária.

## Sprint 01 — homologada

Inclui aplicação WPF, seleção de diretório existente, persistência local,
recuperação de configuração, tratamento de falhas e interface inicial.
O workspace é validado apenas por existência; seu conteúdo não é enumerado,
criado, movido, renomeado, excluído ou modificado.
Configurações pessoais e documentos não pertencem ao repositório.

## Sprint 02 — organização de arquivos

Templates pessoais reutilizáveis em JSON; estruturas mensais e diárias com prévia
e confirmação; exploração rasa com metadados e histórico; abertura explícita pelo
shell do Windows; área temporária existente; salvamento assistido por cópia.

O padrão de nomenclatura é configurável, com sugestões normalizadas e editáveis,
extensão preservada e revisões sugeridas em conflitos. A integridade é conferida
por tamanho e SHA-256. Nenhum documento anterior é sobrescrito, movido ou excluído.
As operações validam os limites do workspace e rejeitam redirecionamentos por links
ou junctions. Arquivos somente online não são lidos automaticamente.

## Adequação 02.1

Hoje apresenta contexto e ações rápidas, com formulários sob demanda. O salvamento
atualiza nome sugerido e prévia automaticamente, preserva edições manuais e usa uma
ação única. Templates têm quatro tokens temporais, idioma dos meses e subpasta
diária, sem migração física. Seletores visuais respeitam o workspace. Listas
atualizam ao entrar, têm duplo clique, tamanhos legíveis e locks do Office ocultos.
Placeholders Cloud Files conhecidos são distinguidos de links e tags desconhecidas;
acesso a conteúdo online depende de ação explícita e disponibilidade do Windows.

## Adequação 02.2

A adequação 02.2 permite geração mensal, diária sob demanda ou todos os dias de
um mês. Campos mínimos seguem o modo, com prévia relativa e resultado textual
efetivo de criados/preservados, inclusive falhas parciais. Templates antigos mantêm
a escolha operacional anterior, sem regravação ou migração automática.

## Sprint 03 — produtividade

Pesquisa explícita, assíncrona e cancelável por nome, extensão, modificação,
diretório/contexto e tags Markdown. Resumos pessoais em `resumo.md`, com contexto
diário, data, edição textual, salvamento explícito, confirmação para criar a pasta
e detecção de conflitos externos. Tags ficam no próprio Markdown. Navegação por
dias e arquivos associados sem calendário complexo. Barra interna com oito
comandos que reutilizam ações da interface. Hoje oferece acesso ao registro diário.

MONTHLY não recebe estrutura diária. Consultar dias não cria arquivos/pastas.
Não há hidratação automática na pesquisa ou no diário, indexação Office/PDF,
índice permanente, serviço, comunicação externa própria ou dependências novas.

Homologação adicional e distribuição pertencem à Sprint 04, não iniciada aqui.
To-do, tarefas recorrentes, widget, gráficos e Codex Monitor ficam no backlog pós-MVP.

Atalhos globais do Windows, monitoramento automático de arquivos, integração com
aplicativos externos além da abertura explícita via shell do Windows, e inteligência
artificial estão fora deste escopo.
