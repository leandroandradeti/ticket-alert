# IT Support Monitor

## Interface

| Tema claro | Tema escuro |
| --- | --- |
| <img src="docs/github-public/monitor-light.png" alt="Monitor de chamados no tema claro" width="280"> | <img src="docs/github-public/monitor-dark.png" alt="Monitor de chamados no tema escuro" width="280"> |

| Tela de login | Painel completo |
| --- | --- |
| <img src="docs/github-public/login.png" alt="Tela de login do IT Support Monitor" width="420"> | <img src="docs/github-public/dashboard.png" alt="Painel completo do IT Support Monitor" width="420"> |

Aplicativo desktop para operação e acompanhamento de chamados de suporte de TI em uma instalação MySQL local. O nome técnico do produto é `ticket-alert`, com interface WinForms integrada a uma aplicação web local.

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
database/seed.sql     Dados iniciais de usuários, status e ocorrências
docs/github-public/   Imagens da interface para referência visual
installer/            Definições dos instaladores EXE e MSI
scripts/              Automação local de publicação dos instaladores
.env.example          Modelo da configuração local
ticket-alert.slnx         Solução .NET
```

## Pré-requisitos

- Windows 10 ou superior.
- .NET 11 SDK ou superior para compilar e executar a partir do código-fonte. O aplicativo aceita o runtime .NET 11 ou uma versão principal posterior.
- Microsoft Edge WebView2 Runtime (normalmente instalado junto com o Microsoft Edge).
- MySQL local (como o serviço do XAMPP/WAMP ou MySQL Server).
- phpMyAdmin é opcional e serve somente para administrar/importar o banco.

## Preparar o banco local

1. Instale e inicie o MySQL. Com XAMPP, inicie o módulo **MySQL** (Apache é necessário apenas para abrir phpMyAdmin).
2. Abra `http://localhost/phpmyadmin`.
3. Na aba **Importar**, selecione `database/schema.sql` e execute. O script cria `it_support_monitor` e suas tabelas.
4. Importe `database/seed.sql` em seguida para carregar os dados iniciais.

O schema inclui `usuarios`, `ocorrencias`, `status`, `comentarios`, `categorias` e `ocorrencia_categorias`, com chaves estrangeiras e índices para autenticação, filtros e associações. As prioridades usam `0` (crítica), `1` (alta), `2` (normal) e `4` (baixa).

## Configurar e executar

Na raiz do repositório, copie o arquivo modelo e ajuste os valores para sua instalação:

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

O arquivo `.env` real é ignorado pelo Git. Em uma instalação, coloque-o ao lado do executável; durante o desenvolvimento, deixe-o na raiz do repositório. Não o publique nem reutilize credenciais locais em ambientes de produção. Também é possível fornecer as mesmas configurações por variáveis de ambiente do Windows; aliases comuns de configuração de banco continuam aceitos.

Execute o aplicativo a partir da raiz:

```powershell
dotnet run --project ticket-alert\ticket-alert.csproj
```

Contas iniciais adicionadas pelo seed:

| Perfil | Usuário | Senha |
|---|---|---|
| Administrador | `admin` | `admin` |
| Usuário comum | `usuario` | `User@123` |

As senhas estão armazenadas no banco como hashes BCrypt. Altere as credenciais iniciais após a implantação em cada ambiente.

Mensagens de login indicam se o MySQL está indisponível, se o banco não existe, se as credenciais do MySQL foram recusadas ou se faltam tabelas. Confira também a porta e o nome do banco no `.env`.

## Testes

Os testes cobrem configuração e aliases, validação BCrypt, papéis, visibilidade, status, prioridades, datas, notificações, endpoint de atualização desativado e mensagens de erro. Eles não exigem MySQL. A propriedade de roll-forward também permite executá-los com runtimes principais posteriores ao .NET 11.

```powershell
dotnet test ticket-alert.Tests\ticket-alert.Tests.csproj
```

## Capturas de tela

As imagens abaixo apresentam a interface em operação:

![Lista de chamados](docs/github-public/dashboard.png)


## Distribuição e atualizações

As definições em `installer/` e o script `scripts/Publish-Release.ps1` permitem gerar EXE e MSI localmente; são necessários Inno Setup 6 e WiX Toolset 6. Os instaladores são publicados self-contained para Windows x64 e incluem o runtime, então os outros PCs não precisam ter o SDK ou o runtime .NET instalados. Os arquivos de saída ficam em `artifacts/`, ignorado pelo Git.

O verificador de atualização automática fica desativado por padrão. Para uma futura distribuição pública, configure `TICKET_ALERT_UPDATE_MANIFEST_URL` com um endpoint HTTPS público que forneça um manifesto compatível com `UpdateManifest`; sem essa variável, a aplicação inicia normalmente e informa que não há endpoint configurado.

## Próximas evoluções

- Adicionar criação e edição de chamados com validação e histórico completo de comentários.
- Amplificar filtros por status e categoria.
- Completar perfis de conexão para cenários MySQL Server além da instalação local.
- Configurar o manifesto HTTPS e a distribuição pública somente após disponibilizar o endpoint de releases.

## Independência e dados

Os scripts de banco fornecem dados iniciais para uma instalação local e podem ser substituídos ou complementados pelos dados da organização. A aplicação conecta-se somente ao MySQL configurado pelo usuário em sua máquina ou rede.
