# IT Support Monitor

## Prévia da interface

| Tema claro | Tema escuro |
| --- | --- |
| <img src="docs/github-public/monitor-preview-light.png" alt="Monitor de chamados no tema claro" width="280"> | <img src="docs/github-public/monitor-preview-dark.png" alt="Monitor de chamados no tema escuro" width="280"> |

| Tela de login | Painel completo |
| --- | --- |
| <img src="docs/github-public/login-preview.png" alt="Tela de login do IT Support Monitor" width="420"> | <img src="docs/github-public/dashboard-preview.png" alt="Painel completo do IT Support Monitor" width="420"> |

Aplicativo desktop independente para acompanhar chamados de suporte de TI em um banco MySQL local. O projeto mantém o nome técnico `ticket-alert` e sua implementação WinForms; os dados e contas incluídos são fictícios e destinados somente a demonstração.

## Funcionalidades

- Login com senhas verificadas por BCrypt e perfis `admin` e `user`.
- Interface desktop completa em HTML, CSS e JavaScript no WebView2, com login, dashboard, filtros, detalhes, central de notificações e configurações.
- Após o login, abre um monitor compacto com atualizações recentes, filtros por todos/status/respostas, indicadores de não lidas e ação para marcar tudo como lido.
- O monitor compacto usa a mesma identidade visual, com abas, lista recente e marcação de leitura; o botão de expansão abre o painel completo sem encerrar a sessão.
- Janela sem bordas com controles e área de arraste próprios; o botão de fechar mantém o comportamento de ocultar na bandeja.
- Visibilidade administrativa ampla; usuários comuns veem chamados que abriram, operam ou têm atribuídos.
- Identificação de solicitante, operador e responsável.
- Monitoramento MySQL assíncrono a cada 30 segundos, com primeira leitura silenciosa, notificações de chamados novos e nova tentativa após perda de conexão.
- Notificações na bandeja do Windows, inclusive com a janela minimizada.
- Temas claro, escuro e hypercolor, configurações e inicialização opcional com o Windows.
- Instaladores EXE e MSI para distribuição manual.

## Tecnologias e arquitetura

- C# / .NET 11 / Windows Forms.
- Microsoft Edge WebView2 para hospedar o frontend HTML integrado ao aplicativo WinForms.
- MySQL local, administrável pelo phpMyAdmin.
- MySqlConnector para consultas parametrizadas e operações assíncronas.
- BCrypt.Net-Next para autenticação.
- xUnit para testes unitários sem depender de um servidor de banco.

`Program.cs` abre `Form1`, um host WinForms sem controles visuais além do WebView2. Após a autenticação, a SPA em `wwwroot/` mostra primeiro o monitor compacto e permite alternar para o painel completo sem encerrar a sessão. Uma ponte local envia comandos ao C# para autenticação, consulta de dados, preferências, atualizações e operações da janela. `UserProfile`, `MySqlTicketMonitorService` e os demais serviços mantêm as regras de autenticação, visibilidade, polling e notificações. A bandeja do Windows restaura a janela, enquanto o polling segue ativo quando ela está oculta.

## Estrutura do repositório

```text
ticket-alert/             Host WinForms e serviços C#
  wwwroot/                Interface HTML, CSS e JavaScript local
ticket-alert.Tests/       Testes xUnit
database/schema.sql   Banco, tabelas, índices e relacionamentos
database/seed.sql     Contas e chamados totalmente fictícios
docs/github-public/   Capturas de tela com conteúdo de demonstração
installer/            Definições dos instaladores EXE e MSI
scripts/              Automação local de publicação dos instaladores
.env.example          Modelo da configuração local
ticket-alert.slnx         Solução .NET
```

## Pré-requisitos

- Windows 10 ou superior.
- .NET 11 SDK ou superior para compilar e executar a partir do código-fonte. O aplicativo aceita o runtime .NET 11 ou uma versão principal posterior.
- Microsoft Edge WebView2 Runtime (normalmente instalado junto com o Microsoft Edge).
- MySQL local (por exemplo, o serviço MySQL do XAMPP/WAMP ou MySQL Server).
- phpMyAdmin é opcional e serve somente para administrar/importar o banco.

## Preparar o banco local

1. Instale e inicie o MySQL. Com XAMPP, inicie o módulo **MySQL** (Apache é necessário apenas para abrir phpMyAdmin).
2. Abra `http://localhost/phpmyadmin`.
3. Na aba **Importar**, selecione `database/schema.sql` e execute. O script cria `it_support_monitor` e suas tabelas.
4. Importe `database/seed.sql` em seguida para adicionar os dados fictícios.

O schema inclui `usuarios`, `ocorrencias`, `status`, `comentarios`, `categorias` e `ocorrencia_categorias`, com chaves estrangeiras e índices para autenticação, filtros e associações. As prioridades usam `0` (crítica), `1` (alta), `2` (normal) e `4` (baixa).

## Configurar e executar

Na raiz do repositório, copie o exemplo e ajuste os valores para sua instalação:

```powershell
Copy-Item .env.example .env
```

Configuração padrão para MySQL local com conta `root` sem senha:

```env
TICKET_ALERT_DB_SERVER=127.0.0.1
TICKET_ALERT_DB_PORT=3306
TICKET_ALERT_DB_NAME=it_support_monitor
TICKET_ALERT_DB_USER=root
TICKET_ALERT_DB_PASSWORD=
```

O arquivo `.env` real é ignorado pelo Git. Em uma instalação, coloque-o ao lado do executável; durante o desenvolvimento, deixe-o na raiz do repositório. Não o publique nem use a senha de demonstração fora de um ambiente local descartável. Também é possível fornecer as mesmas configurações por variáveis de ambiente do Windows; aliases comuns de configuração de banco continuam aceitos.

Execute o aplicativo a partir da raiz:

```powershell
dotnet run --project ticket-alert\ticket-alert.csproj
```

Contas fictícias adicionadas pelo seed:

| Perfil | Usuário | Senha |
|---|---|---|
| Administrador | `admin` | `admin` |
| Usuário comum | `usuario` | `User@123` |

As senhas estão armazenadas no banco como hashes BCrypt. Não reutilize essas credenciais em outros sistemas.

Mensagens de login indicam se o MySQL está indisponível, se o banco não existe, se as credenciais do MySQL foram recusadas ou se faltam tabelas. Confira também a porta e o nome do banco no `.env`.

## Testes

Os testes cobrem configuração e aliases, validação BCrypt, papéis, visibilidade, status, prioridades, datas, notificações, endpoint de atualização desativado e mensagens de erro. Eles não exigem MySQL. A propriedade de roll-forward também permite executá-los com runtimes principais posteriores ao .NET 11.

```powershell
dotnet test ticket-alert.Tests\ticket-alert.Tests.csproj
```

## Capturas de tela

As imagens usam somente nomes e registros de demonstração:

![Lista de chamados de demonstração](docs/github-public/ticket-list-public.png)

![Detalhes de chamado de demonstração](docs/github-public/ticket-details-public.png)

## Distribuição e atualizações

As definições em `installer/` e o script `scripts/Publish-Release.ps1` permitem gerar EXE e MSI localmente; são necessários Inno Setup 6 e WiX Toolset 6. Os instaladores são publicados self-contained para Windows x64 e incluem o runtime, então os outros PCs não precisam ter o SDK ou o runtime .NET instalados. Os arquivos de saída ficam em `artifacts/`, ignorado pelo Git.

O verificador de atualização automática fica desativado por padrão. Para uma futura distribuição pública, configure `TICKET_ALERT_UPDATE_MANIFEST_URL` com um endpoint HTTPS público que forneça um manifesto compatível com `UpdateManifest`; sem essa variável, a aplicação inicia normalmente e informa que não há endpoint configurado.

## Roadmap

- Adicionar criação e edição de chamados com validação e histórico de comentários.
- Exibir filtros dedicados por status e categoria.
- Evoluir a configuração de conexão para perfis locais e documentação de MySQL Server.
- Configurar distribuição pública e endpoint de releases somente quando estiverem disponíveis.

## Independência e dados

Este repositório é uma adaptação independente para portfólio pessoal. O banco, as contas, as categorias, os chamados e os exemplos incluídos são fictícios; a aplicação conecta-se somente ao MySQL configurado pelo usuário em sua máquina local.
