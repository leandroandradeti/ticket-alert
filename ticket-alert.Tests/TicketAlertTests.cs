using System.Net;
using TicketAlert;
using MySqlConnector;

namespace TicketAlert.Tests;

public class TicketAlertTests
{
    [Fact]
    public async Task TicketMonitorService_ParsesTicketApiPayload()
    {
        const string payload = """
            {
              "tickets": [
                { "id": 42, "title": "Computador lento", "status": "open", "priority": "high" },
                { "id": 88, "title": "Acesso liberado", "status": "resolved", "priority": "medium" }
              ]
            }
            """;
        var service = new TicketMonitorService(
            new HttpClient(new StubHttpMessageHandler(payload)),
            "https://api.tickets.local.test/api/tickets");

        var tickets = await service.PollAsync();

        Assert.Equal(2, tickets.Count);
        Assert.Equal(42, tickets[0].Id);
        Assert.Equal(TicketStatus.Open, tickets[0].Status);
        Assert.Equal(TicketStatus.Resolved, tickets[1].Status);
    }

    [Fact]
    public void AppConfiguration_ReadsLocalEnvFileAndCommonDatabaseAliases()
    {
        using var env = new TemporaryEnvFile(
            "DB_HOST=127.0.0.1\nDB_PORT=3307\nDB_NAME=it_support_monitor\nDB_USER=root\nDB_PASSWORD=\n");

        var configuration = AppConfiguration.LoadFromFile(env.Path);
        var connectionString = new MySqlConnectionStringBuilder(configuration.GetMySqlConnectionString());

        Assert.Equal("127.0.0.1", connectionString.Server);
        Assert.Equal((uint)3307, connectionString.Port);
        Assert.Equal("it_support_monitor", connectionString.Database);
        Assert.Equal("root", connectionString.UserID);
        Assert.Equal(string.Empty, connectionString.Password);
    }

    [Fact]
    public void AppConfiguration_UsesLocalDefaultsForMissingEnvFile()
    {
        using var env = new TemporaryEnvFile(string.Empty);
        var connectionString = new MySqlConnectionStringBuilder(AppConfiguration.LoadFromFile(env.Path).GetMySqlConnectionString());

        Assert.Equal("127.0.0.1", connectionString.Server);
        Assert.Equal((uint)3306, connectionString.Port);
        Assert.Equal("it_support_monitor", connectionString.Database);
        Assert.Equal("root", connectionString.UserID);
        Assert.Equal(string.Empty, connectionString.Password);
    }

    [Fact]
    public void AppConfiguration_RejectsInvalidDatabasePort()
    {
        using var env = new TemporaryEnvFile("DB_PORT=invalid\n");
        var configuration = AppConfiguration.LoadFromFile(env.Path);

        var exception = Assert.Throws<InvalidOperationException>(configuration.GetMySqlConnectionString);

        Assert.Contains("porta", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void AppConfiguration_RejectsMalformedConnectionString()
    {
        using var env = new TemporaryEnvFile("TICKET_ALERT_CONNECTION_STRING=not-a-connection-string\n");
        var configuration = AppConfiguration.LoadFromFile(env.Path);

        var exception = Assert.Throws<InvalidOperationException>(configuration.GetMySqlConnectionString);

        Assert.Contains("inválida", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void UserProfile_ResolvesAdministratorAndCommonRoles()
    {
        var admin = UserProfile.CreateFromDatabaseRecord(1, "admin", "Administrador Principal", "admin");
        var common = UserProfile.CreateFromDatabaseRecord(2, "usuario", "Usuário Operacional", "user");

        Assert.NotNull(admin);
        Assert.Equal(UserRole.Admin, admin!.Role);
        Assert.NotNull(common);
        Assert.Equal(UserRole.Common, common!.Role);
        Assert.Null(UserProfile.CreateFromDatabaseRecord(3, "blocked", "Blocked", "disabled"));
    }

    [Fact]
    public void UserProfile_VerifiesBCryptAndDoesNotAcceptPlainText()
    {
        const string password = "Initial!Pass123";
        var hash = BCrypt.Net.BCrypt.HashPassword(password, 10);

        Assert.True(UserProfile.IsPasswordValid(password, hash));
        Assert.False(UserProfile.IsPasswordValid("incorrect", hash));
        Assert.False(UserProfile.IsPasswordValid(password, password));
        Assert.False(UserProfile.IsPasswordValid(" " + password, hash));
        Assert.False(UserProfile.IsPasswordValid(password, "invalid-hash"));
    }

    [Fact]
    public void UserProfile_SeedHashesMatchDocumentedPasswords()
    {
        Assert.True(UserProfile.IsPasswordValid(
            "admin",
            "$2a$12$J8fX73qwkd3ATNqmMvkUBOsPcxpuHMeJQ2XY6oobjlzYHLB34097K"));
        Assert.False(UserProfile.IsPasswordValid(
            "Admin@123",
            "$2a$12$J8fX73qwkd3ATNqmMvkUBOsPcxpuHMeJQ2XY6oobjlzYHLB34097K"));
        Assert.True(UserProfile.IsPasswordValid(
            "User@123",
            "$2b$12$AdEYUDDHAbW6sOC6WYorXecYCjeOugE3KStplHdyHPzWfJD8sqDTi"));
        Assert.False(UserProfile.IsPasswordValid(
            "Admin@123",
            "$2b$12$AdEYUDDHAbW6sOC6WYorXecYCjeOugE3KStplHdyHPzWfJD8sqDTi"));
    }

    [Fact]
    public void TicketVisibility_AppliesAdministratorAndAssignmentRules()
    {
        var admin = new UserProfile(1, "admin", UserRole.Admin);
        var user = new UserProfile(2, "usuario");
        var notAssigned = new UserProfile(3, "other");
        var openedByUser = new TicketItem(10, "Solicitado", TicketStatus.Open, 2) { OpenedById = 2 };
        var operatedByUser = new TicketItem(11, "Em atendimento", TicketStatus.Open, 2) { OperatorId = 2 };
        var assignedToUser = new TicketItem(12, "Atribuído", TicketStatus.Open, 2) { ResponsibleId = 2 };
        var unrelated = new TicketItem(13, "Outro", TicketStatus.Open, 2) { OpenedById = 4 };

        Assert.True(TicketVisibility.CanView(unrelated, admin));
        Assert.True(TicketVisibility.CanView(openedByUser, user));
        Assert.True(TicketVisibility.CanView(operatedByUser, user));
        Assert.True(TicketVisibility.CanView(assignedToUser, user));
        Assert.False(TicketVisibility.CanView(unrelated, user));
        Assert.False(TicketVisibility.CanView(unrelated, notAssigned));
    }

    [Fact]
    public void MySqlTicketMonitorService_BuildsRoleAwareParameterizedQueries()
    {
        var administratorQuery = MySqlTicketMonitorService.BuildQuery(new UserProfile(1, "admin", UserRole.Admin));
        var userQuery = MySqlTicketMonitorService.BuildQuery(new UserProfile(2, "usuario"));

        Assert.DoesNotContain("@userId", administratorQuery, StringComparison.Ordinal);
        Assert.Contains("o.solicitante_id = @userId", userQuery, StringComparison.Ordinal);
        Assert.Contains("o.operador_id = @userId", userQuery, StringComparison.Ordinal);
        Assert.Contains("o.responsavel_id = @userId", userQuery, StringComparison.Ordinal);
        Assert.Contains("LIMIT @limit", userQuery, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Aberto", TicketStatus.Open)]
    [InlineData("Em atendimento", TicketStatus.Open)]
    [InlineData("Pendente", TicketStatus.Pending)]
    [InlineData("Resolvido", TicketStatus.Resolved)]
    [InlineData("Fechado", TicketStatus.Closed)]
    [InlineData("desconhecido", TicketStatus.Unknown)]
    public void MySqlTicketMonitorService_MapsStatuses(string status, TicketStatus expected)
    {
        Assert.Equal(expected, MySqlTicketMonitorService.ParseStatus(status));
    }

    [Theory]
    [InlineData("0000-00-00 00:00:00", null)]
    [InlineData("0000-00-00", null)]
    [InlineData("2024-08-18 10:30:15", "2024-08-18 10:30:15")]
    public void MySqlTicketMonitorService_ParsesDates(string? value, string? expected)
    {
        var parsed = MySqlTicketMonitorService.TryParseDateTime(value);

        if (expected is null)
        {
            Assert.Null(parsed);
            return;
        }

        Assert.NotNull(parsed);
        Assert.Equal(expected, parsed!.Value.ToString("yyyy-MM-dd HH:mm:ss"));
    }

    [Theory]
    [InlineData(0, TicketPriorityLevel.Critical)]
    [InlineData(1, TicketPriorityLevel.High)]
    [InlineData(2, TicketPriorityLevel.Normal)]
    [InlineData(4, TicketPriorityLevel.Low)]
    public void TicketPriorityHelper_MapsDatabasePriorities(int value, TicketPriorityLevel expected)
    {
        Assert.Equal(expected, TicketPriorityHelper.GetPriorityLevel(value));
    }

    [Fact]
    public void Form1_FiltersOpenAndPendingTickets()
    {
        var tickets = new[]
        {
            new TicketItem(1, "Aberto", TicketStatus.Open, 1),
            new TicketItem(2, "Pendente", TicketStatus.Pending, 2),
            new TicketItem(3, "Fechado", TicketStatus.Closed, 3),
            new TicketItem(4, "Resolvido", TicketStatus.Resolved, 1)
        };

        var visible = Form1.FilterOpenTickets(tickets);

        Assert.Equal(new[] { 1, 2 }, visible.Select(ticket => ticket.Id));
    }

    [Theory]
    [InlineData(TicketStatus.Pending, TicketActionCategory.MyAction, true)]
    [InlineData(TicketStatus.Resolved, TicketActionCategory.UserWaiting, true)]
    [InlineData(TicketStatus.Open, TicketActionCategory.TechnicalInProgress, false)]
    [InlineData(TicketStatus.Closed, TicketActionCategory.History, false)]
    public void TicketActionClassifier_MapsStatusesToNotifications(
        TicketStatus status,
        TicketActionCategory expectedCategory,
        bool expectedNotification)
    {
        var action = TicketActionClassifier.Classify(new TicketItem(1, "Chamado", status, 2));

        Assert.Equal(expectedCategory, action.Category);
        Assert.Equal(expectedNotification, action.ShouldNotify);
    }

    [Theory]
    [InlineData(false, true, false)]
    [InlineData(true, false, false)]
    [InlineData(true, true, true)]
    public void TicketNotificationPolicy_NotifiesOnlyNewTicketsAfterInitialPoll(
        bool initialPollCompleted,
        bool isNew,
        bool expected)
    {
        Assert.Equal(expected, TicketNotificationPolicy.ShouldNotify(initialPollCompleted, isNew));
    }

    [Theory]
    [InlineData(false, true, true, false)]
    [InlineData(true, true, false, true)]
    [InlineData(true, false, true, true)]
    [InlineData(true, false, false, false)]
    public void TicketNotificationPolicy_NotifiesNewTicketsAndStatusChanges(
        bool initialPollCompleted,
        bool isNew,
        bool statusChanged,
        bool expected)
    {
        Assert.Equal(expected, TicketNotificationPolicy.ShouldNotify(initialPollCompleted, isNew, statusChanged));
    }

    [Theory]
    [InlineData(UiThemeMode.Light, UiThemeMode.Dark)]
    [InlineData(UiThemeMode.Dark, UiThemeMode.Hyper)]
    [InlineData(UiThemeMode.Hyper, UiThemeMode.Light)]
    public void UiThemeMode_CyclesThroughAllThemes(UiThemeMode current, UiThemeMode expected)
    {
        Assert.Equal(expected, UiThemeModeExtensions.Next(current));
    }

    [Theory]
    [InlineData(269, "Carla", "Carla")]
    [InlineData(269, null, "ID 269")]
    [InlineData(0, null, "Não informado")]
    public void Form1_FormatsResolvedUserLabels(int userId, string? displayName, string expected)
    {
        var mapping = displayName is null
            ? new Dictionary<int, string>()
            : new Dictionary<int, string> { [userId] = displayName };

        Assert.Equal(expected, Form1.FormatUserLabel(userId, mapping));
    }

    [Theory]
    [InlineData("1.0.0", "1.0.1", true)]
    [InlineData("1.1.0", "1.0.9", false)]
    [InlineData("1.2.0", "1.2.0", false)]
    public void UpdateVersionComparer_IdentifiesNewerReleases(string current, string latest, bool expected)
    {
        Assert.Equal(expected, UpdateVersionComparer.IsNewer(latest, current));
    }

    [Fact]
    public async Task AppUpdateChecker_DisablesUpdatesWhenNoEndpointIsConfigured()
    {
        var checker = new AppUpdateChecker(string.Empty, "1.0.0");

        var result = await checker.CheckAsync();

        Assert.False(result.HasUpdate);
        Assert.Contains("não estão configuradas", result.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task AppUpdateChecker_RejectsInsecureManifestUrl()
    {
        var checker = new AppUpdateChecker("http://updates.example.test/manifest.json", "1.0.0");

        var result = await checker.CheckAsync();

        Assert.False(result.HasUpdate);
        Assert.Contains("não é seguro", result.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData(1042, "MySQL indisponível")]
    [InlineData(1045, "Falha de autenticação")]
    [InlineData(1049, "banco it_support_monitor não existe")]
    [InlineData(1146, "Tabelas ausentes")]
    public void DatabaseErrorMessages_ExplainLocalConnectionFailures(int errorNumber, string expectedText)
    {
        Assert.Contains(expectedText, DatabaseErrorMessages.Describe(errorNumber), StringComparison.OrdinalIgnoreCase);
    }

    private sealed class TemporaryEnvFile : IDisposable
    {
        private readonly Dictionary<string, string?> _originalValues;
        public string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"{Guid.NewGuid():N}.env");

        public TemporaryEnvFile(string contents)
        {
            _originalValues = GetEnvironmentKeys().ToDictionary(
                key => key,
                Environment.GetEnvironmentVariable,
                StringComparer.OrdinalIgnoreCase);
            ClearEnvironmentValues();
            File.WriteAllText(Path, contents);
        }

        public void Dispose()
        {
            foreach (var (key, value) in _originalValues)
            {
                Environment.SetEnvironmentVariable(key, value);
            }
            File.Delete(Path);
        }

        private static IEnumerable<string> GetEnvironmentKeys()
        {
            return new[]
            {
                "TICKET_ALERT_CONNECTION_STRING",
                "TICKET_ALERT_DB_SERVER", "TICKET_ALERT_DB_PORT", "TICKET_ALERT_DB_NAME",
                "TICKET_ALERT_DB_USER", "TICKET_ALERT_DB_PASSWORD",
                "DB_HOST", "DB_PORT", "DB_NAME", "DB_USER", "DB_PASSWORD",
                "SQL_SERVER", "SQL_PORT", "SQL_DB", "SQL_USER", "SQL_PASSWD",
                "MYSQL_HOST", "MYSQL_PORT", "MYSQL_DATABASE", "MYSQL_USER", "MYSQL_PASSWORD",
                "HOST", "DATABASE", "USERNAME", "PASSWORD"
            };
        }

        private static void ClearEnvironmentValues()
        {
            foreach (var key in GetEnvironmentKeys())
            {
                Environment.SetEnvironmentVariable(key, null);
            }
        }
    }

    private sealed class StubHttpMessageHandler(string responseBody) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(responseBody)
            });
        }
    }
}
