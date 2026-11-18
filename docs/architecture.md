# Arquitetura mínima

Um projeto de aplicação C# / .NET 10 / WPF, com MVVM simples. Um projeto executável
separado contém os testes. Não há framework MVVM, container de DI, WebView, Electron,
banco de dados, pacotes externos ou serviços de rede.

## Responsabilidades

- `App`: compõe explicitamente o serviço, seletor, viewmodel e janela.
- `Models/AppSettings`: contrato JSON com `WorkspacePath`.
- `Services/SettingsService`: leitura, validação e gravação da configuração.
- `Services/WorkspacePicker`: adaptador do `Microsoft.Win32.OpenFolderDialog`;
  a interface pequena permite simular seleção/cancelamento nos testes.
- `ViewModels/MainViewModel`: estado, mensagens e comandos da tela.
- `ViewModels/RelayCommand`: implementação mínima de `ICommand`.
- `Views/MainWindow`: apresentação XAML e atribuição do `DataContext`.

O alvo é `net10.0-windows`, exigido pelo WPF. A solution usa o formato `.sln`
explicitamente suportado pelo SDK 10. Não há pastas internas sem responsabilidade.

## Configuração e segurança operacional

O caminho padrão é resolvido com `Environment.SpecialFolder.LocalApplicationData`,
sem caminhos de máquina fixos. Somente a confirmação de um diretório existente
grava `%LOCALAPPDATA%\Workdir\settings.json`.

O serviço exige caminho absoluto, não vazio e sem NUL. A existência é verificada
com `Directory.Exists`; isso não garante permissões futuras de leitura ou escrita,
e nenhuma prova de escrita no workspace é feita nesta sprint.

A gravação escreve primeiro um arquivo temporário exclusivo na pasta de configuração
e depois substitui o JSON. Falhas esperadas de I/O, permissões e desserialização
viram mensagens. A configuração anterior é mantida em falhas de gravação;
arquivos temporários próprios têm limpeza de melhor esforço.
Configuração ausente ou inválida não é recriada automaticamente. Um JSON inválido
é preservado até o usuário confirmar uma seleção válida.

Leitura/gravação do pequeno arquivo de configuração são síncronas. Não há timers,
watchers ou tarefas em segundo plano. Diretórios de rede indisponíveis podem fazer
o Windows demorar a responder; não há suporte específico a acesso remoto nesta sprint.
A data é a data local no momento da criação da tela. `F5` atualiza as propriedades
exibidas, incluindo a data, sem tarefas periódicas.

## Testes

Runner próprio e pequeno, executado com `dotnet run`, sem pacotes de teste.
Verifica persistência real em pasta temporária, entradas inválidas, falhas de I/O,
cancelamento, comandos, recuperação e integridade de documento fictício.
O smoke test de janela usa STA e o dispatcher WPF. O seletor nativo requer também
validação interativa no desktop; o fluxo do viewmodel usa um seletor simulado.
