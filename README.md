# Workdir

Ferramenta desktop pessoal para produtividade e organização documental. Genérica,
local e offline, com o sistema de arquivos como fonte de verdade, sem banco de dados
ou telemetria. A Sprint 01 entrega somente a fundação e a configuração de workspace.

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

O aplicativo grava apenas `%LOCALAPPDATA%\Workdir\settings.json`, após uma seleção
confirmada. Não cria pastas nem lê ou modifica documentos no workspace.
Cancelar mantém a configuração. Erros de leitura, JSON inválido, diretório ausente
e falhas de gravação recebem feedback textual; uma nova seleção permite recuperar.

## Testes

```powershell
dotnet run --project tests/Workdir.Tests --configuration Release --no-build
git diff --check
```

O projeto de testes é um executável sem dependências externas, com código de saída
0 no sucesso e 1 na falha. **`dotnet test` não executa esta suíte.** Os testes usam
somente dados fictícios sob uma pasta temporária exclusiva e abrem brevemente uma
janela WPF; precisam de sessão Windows com desktop disponível.

## Documentação

- [Produto e limites](docs/product.md)
- [Arquitetura](docs/architecture.md)
- [Roadmap de quatro sprints](docs/roadmap.md)
- [Resultado e evidências da Sprint 01](docs/sprint-01-result.md)

Templates, criação de diretórios, salvamento de documentos, pesquisa, diário, tags
e comandos internos ainda não estão implementados. Distribuição self-contained
Windows x64 será tratada na Sprint 04.
