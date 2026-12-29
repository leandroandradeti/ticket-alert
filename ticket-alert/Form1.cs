using System.Diagnostics;
using System.Drawing;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using MySqlConnector;
using Timer = System.Windows.Forms.Timer;

namespace TicketAlert;

public sealed class Form1 : Form
{
    private const string VirtualHostName = "ticket-alert.local";
    private const int PollIntervalMilliseconds = 30_000;
    private const int WmNcHitTest = 0x0084;
    private const int HtLeft = 10;
    private const int HtRight = 11;
    private const int HtTop = 12;
    private const int HtTopLeft = 13;
    private const int HtTopRight = 14;
    private const int HtBottom = 15;
    private const int HtBottomLeft = 16;
    private const int HtBottomRight = 17;
    private const int WmNcLButtonDown = 0x00A1;
    private const int HtCaption = 2;
    private const int ResizeGrip = 7;
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private readonly WebView2 _webView;
    private readonly Timer _pollTimer;
    private readonly NotifyIcon _notifyIcon;
    private readonly HttpClient _updateHttpClient = new() { Timeout = TimeSpan.FromSeconds(5) };
    private readonly SemaphoreSlim _pollGate = new(1, 1);
    private readonly Dictionary<int, TicketStatus> _observedTicketStatuses = new();
    private readonly Dictionary<int, string> _userDisplayNames = new();
    private readonly List<TicketNotification> _notifications = new();
    private readonly HashSet<long> _observedCommentIds = new();
    private readonly HashSet<long> _unreadCommentIds = new();
    private readonly AppConfiguration _configuration;
    private MySqlTicketMonitorService? _ticketMonitorService;
    private UserProfile? _userProfile;
    private string? _connectionString;
    private string? _configurationError;
    private List<TicketItem> _currentTickets = new();
    private List<TicketComment> _currentComments = new();
    private bool _initialPollCompleted;
    private bool _databaseUnavailable;
    private bool _allowApplicationExit;
    private bool _dashboardOpen;
    private bool _monitorAlwaysOnTop;
    private string? _lastReportedWindowState;
    private bool? _lastReportedDashboardOpen;
    private bool? _lastReportedAlwaysOnTop;

    private sealed record SessionPayload(int UserId, string Username, string? DisplayName, string Role);

    private sealed record TicketPayload(
        int Id,
        string Title,
        string Description,
        string StatusKey,
        string StatusLabel,
        string PriorityKey,
        string PriorityLabel,
        string Requester,
        string Operator,
        string Responsible,
        string OpenedAt,
        string Age);

    private sealed record DashboardEventPayload(
        string Id,
        int TicketKey,
        string TicketId,
        string Type,
        string Title,
        string? From,
        string? To,
        string Age,
        bool Unread,
        string Detail,
        string? Author,
        string? Summary,
        DateTime CreatedAt);

    public Form1(UserProfile? userProfile = null, string? connectionString = null)
    {
        Text = AppReleaseInfo.DisplayName;
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.None;
        MinimumSize = new Size(452, 520);
        ClientSize = new Size(452, 520);
        WindowState = FormWindowState.Normal;
        BackColor = Color.FromArgb(245, 247, 251);
        ShowInTaskbar = true;
        KeyPreview = true;
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath) ?? SystemIcons.Application;

        _configuration = LoadConfiguration();
        try
        {
            _connectionString = !string.IsNullOrWhiteSpace(connectionString)
                ? connectionString
                : _configuration.GetMySqlConnectionString();
        }
        catch (Exception exception)
        {
            _configurationError = DatabaseErrorMessages.Describe(exception);
        }

        _userProfile = userProfile;
        if (_userProfile is not null && _connectionString is not null)
        {
            _ticketMonitorService = new MySqlTicketMonitorService(_connectionString);
        }

        _webView = new WebView2
        {
            Dock = DockStyle.Fill,
            DefaultBackgroundColor = BackColor
        };
        Controls.Add(_webView);

        _notifyIcon = new NotifyIcon
        {
            Text = AppReleaseInfo.DisplayName,
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath) ?? SystemIcons.Application,
            BalloonTipTitle = "Chamados",
            Visible = true
        };
        _notifyIcon.Click += (_, _) => ShowMainWindow();

        _pollTimer = new Timer { Interval = PollIntervalMilliseconds };
        _pollTimer.Tick += async (_, _) => await PollAndNotifyAsync();

        FormClosing += HandleFormClosing;
        Resize += (_, _) => SendWindowState();
        Shown += async (_, _) => await InitializeDashboardAsync();

        if (_userProfile is not null && _ticketMonitorService is not null)
        {
            _pollTimer.Start();
        }
    }

    private static AppConfiguration LoadConfiguration()
    {
        var resolvedPath = AppConfiguration.ResolveConfigPath(
            AppDomain.CurrentDomain.BaseDirectory,
            Environment.CurrentDirectory);
        return resolvedPath is null
            ? AppConfiguration.Empty()
            : AppConfiguration.LoadFromFile(resolvedPath);
    }

    private async Task InitializeDashboardAsync()
    {
        try
        {
            await _webView.EnsureCoreWebView2Async();
            var core = _webView.CoreWebView2;
            core.Settings.AreDefaultContextMenusEnabled = false;
            core.Settings.AreDevToolsEnabled = false;
            core.Settings.IsStatusBarEnabled = false;
            core.Settings.IsZoomControlEnabled = false;
            core.Settings.IsWebMessageEnabled = true;
            core.SetVirtualHostNameToFolderMapping(
                VirtualHostName,
                Path.Combine(AppContext.BaseDirectory, "wwwroot"),
                CoreWebView2HostResourceAccessKind.DenyCors);
            core.NavigationStarting += (_, eventArgs) =>
            {
                if (!Uri.TryCreate(eventArgs.Uri, UriKind.Absolute, out var uri)
                    || uri.Scheme != Uri.UriSchemeHttps
                    || !uri.Host.Equals(VirtualHostName, StringComparison.OrdinalIgnoreCase))
                {
                    eventArgs.Cancel = true;
                    AppLog.Write($"Navigation blocked from WebView2: {eventArgs.Uri}");
                }
            };
            core.WebMessageReceived += HandleWebMessageReceived;
            core.NavigationCompleted += (_, eventArgs) =>
            {
                if (!eventArgs.IsSuccess)
                {
                    AppLog.Write($"WebView2 navigation failed: {eventArgs.WebErrorStatus}");
                }
            };
            core.Navigate($"https://{VirtualHostName}/index.html");
        }
        catch (WebView2RuntimeNotFoundException exception)
        {
            AppLog.Write(exception);
            ShowHostFailure(exception.Message);
        }
        catch (COMException exception)
        {
            AppLog.Write(exception);
            ShowHostFailure(exception.Message);
        }
        catch (InvalidOperationException exception)
        {
            AppLog.Write(exception);
            ShowHostFailure(exception.Message);
        }
        catch (DirectoryNotFoundException exception)
        {
            AppLog.Write(exception);
            ShowHostFailure("Os arquivos da interface não foram encontrados.");
        }
    }

    private void ShowHostFailure(string message)
    {
        if (_webView.CoreWebView2 is not { } core)
        {
            _allowApplicationExit = true;
            _notifyIcon.Visible = false;
            Close();
            return;
        }

        var encodedMessage = System.Net.WebUtility.HtmlEncode(message);
        core.NavigateToString($"""
            <!doctype html><html lang="pt-BR"><meta charset="utf-8">
            <title>Falha ao iniciar</title>
            <body style="margin:0;padding:48px;background:#f5f7fb;color:#192238;font:14px 'Segoe UI',sans-serif">
            <h1>Não foi possível iniciar a interface</h1><p>{encodedMessage}</p>
            <p>Consulte o log em %LOCALAPPDATA%\ITSupportMonitor\Logs\app.log.</p></body></html>
            """);
    }

    private async void HandleWebMessageReceived(object? sender, CoreWebView2WebMessageReceivedEventArgs eventArgs)
    {
        string? requestId = null;
        try
        {
            using var document = JsonDocument.Parse(eventArgs.WebMessageAsJson);
            var root = document.RootElement;
            requestId = ReadString(root, "requestId");
            var type = ReadString(root, "type");
            if (string.IsNullOrWhiteSpace(type))
            {
                Respond(requestId, false, error: "A interface enviou uma solicitação inválida.");
                return;
            }

            switch (type)
            {
                case "ready":
                    SendInitialize();
                    SendWindowState();
                    if (_userProfile is not null)
                    {
                        ShowMonitorWindow();
                        SendSession();
                        Respond(requestId, true, new { ready = true });
                        await PollAndNotifyAsync();
                        return;
                    }
                    Respond(requestId, true, new { ready = true });
                    break;
                case "login":
                    await LoginAsync(root, requestId);
                    break;
                case "logout":
                    Logout();
                    Respond(requestId, true, new { loggedOut = true });
                    break;
                case "dashboard-open":
                    EnsureAuthenticated();
                    ShowDashboardWindow();
                    Respond(requestId, true, new { dashboardOpen = true });
                    break;
                case "monitor-open":
                    EnsureAuthenticated();
                    ShowMonitorWindow();
                    Respond(requestId, true, new { dashboardOpen = false });
                    break;
                case "refresh":
                    EnsureAuthenticated();
                    await PollAndNotifyAsync();
                    Respond(requestId, true, new { refreshed = true });
                    break;
                case "read-all":
                    _notifications.Clear();
                    _unreadCommentIds.Clear();
                    UpdateDashboard();
                    Respond(requestId, true, new { marked = true });
                    break;
                case "read-ticket":
                    MarkTicketRead(ReadInt32(root, "ticketKey"));
                    Respond(requestId, true, new { marked = true });
                    break;
                case "open-ticket":
                    OpenTicket(ReadInt32(root, "ticketKey"), requestId);
                    break;
                case "settings-get":
                    Respond(requestId, true, new
                    {
                        startupEnabled = AppStartupManager.IsEnabled(),
                        alwaysOnTop = _monitorAlwaysOnTop,
                        version = AppReleaseInfo.CurrentVersion
                    });
                    break;
                case "startup-set":
                    AppStartupManager.SetEnabled(ReadBoolean(root, "enabled"));
                    Respond(requestId, true, new { enabled = AppStartupManager.IsEnabled() });
                    break;
                case "update-check":
                    await CheckForUpdatesAsync(requestId);
                    break;
                case "update-install":
                    await InstallUpdateAsync(requestId);
                    break;
                case "window-minimize":
                    WindowState = FormWindowState.Minimized;
                    Respond(requestId, true, new { minimized = true });
                    break;
                case "window-maximize":
                    WindowState = WindowState == FormWindowState.Maximized
                        ? FormWindowState.Normal
                        : FormWindowState.Maximized;
                    Respond(requestId, true, new { maximized = WindowState == FormWindowState.Maximized });
                    break;
                case "window-topmost-toggle":
                    EnsureAuthenticated();
                    _monitorAlwaysOnTop = !_monitorAlwaysOnTop;
                    TopMost = _monitorAlwaysOnTop && !_dashboardOpen;
                    SendWindowState();
                    Respond(requestId, true, new { alwaysOnTop = _monitorAlwaysOnTop });
                    break;
                case "window-close":
                    Close();
                    Respond(requestId, true, new { hidden = !Visible, dashboardClosed = !_dashboardOpen });
                    break;
                case "window-drag":
                    BeginWindowDrag();
                    Respond(requestId, true, new { moved = true });
                    break;
                case "exit":
                    Respond(requestId, true, new { exiting = true });
                    ExitApplication();
                    break;
                default:
                    Respond(requestId, false, error: "A ação solicitada não é suportada.");
                    break;
            }
        }
        catch (JsonException exception)
        {
            AppLog.Write(exception);
            Respond(requestId, false, error: "A solicitação enviada pela interface é inválida.");
        }
        catch (Exception exception)
        {
            AppLog.Write(exception);
            Respond(requestId, false, error: DatabaseErrorMessages.Describe(exception));
        }
    }

    private void SendInitialize()
    {
        var remembered = RememberedCredentialsStore.Load();
        SendMessage(new
        {
            type = "initialize",
            version = AppReleaseInfo.CurrentVersion,
            rememberedUsername = remembered.Username,
            rememberedPassword = remembered.Password,
            startupError = _configurationError,
            user = CreateSessionPayload()
        });
        if (_configurationError is not null)
        {
            SendDashboardError(_configurationError);
        }
    }

    private async Task LoginAsync(JsonElement root, string? requestId)
    {
        if (_configurationError is not null || string.IsNullOrWhiteSpace(_connectionString))
        {
            Respond(requestId, false, error: _configurationError ?? "A conexão com o banco não está configurada.");
            return;
        }

        var username = ReadString(root, "username")?.Trim();
        var password = ReadString(root, "password");
        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrEmpty(password))
        {
            Respond(requestId, false, error: "Informe usuário e senha.");
            return;
        }

        var authenticatedUser = await UserProfile.AuthenticateAsync(_connectionString, username, password);
        if (authenticatedUser is null)
        {
            Respond(requestId, false, error: "Usuário ou senha inválidos.");
            return;
        }

        RememberedCredentialsStore.Save(
            username,
            password,
            ReadBoolean(root, "rememberUser"),
            ReadBoolean(root, "rememberPassword"));
        _userProfile = authenticatedUser;
        _ticketMonitorService = new MySqlTicketMonitorService(_connectionString);
        ResetSessionState();
        ShowMonitorWindow();
        _pollTimer.Start();
        Respond(requestId, true, new { user = CreateSessionPayload() });
        SendSession();
        await PollAndNotifyAsync();
    }

    private void Logout()
    {
        _pollTimer.Stop();
        _userProfile = null;
        _ticketMonitorService = null;
        ResetSessionState();
        ShowLoginWindow();
        SendMessage(new { type = "session", user = (SessionPayload?)null });
        UpdateDashboard();
    }

    private void ResetSessionState()
    {
        _observedTicketStatuses.Clear();
        _userDisplayNames.Clear();
        _notifications.Clear();
        _observedCommentIds.Clear();
        _unreadCommentIds.Clear();
        _currentTickets.Clear();
        _currentComments.Clear();
        _initialPollCompleted = false;
        _databaseUnavailable = false;
    }

    private SessionPayload? CreateSessionPayload()
    {
        return _userProfile is null
            ? null
            : new SessionPayload(
                _userProfile.UserId,
                _userProfile.Username,
                _userProfile.DisplayName,
                _userProfile.Role == UserRole.Admin ? "admin" : "user");
    }

    private void SendSession()
    {
        SendMessage(new { type = "session", user = CreateSessionPayload() });
    }

    private async Task PollAndNotifyAsync()
    {
        if (_ticketMonitorService is null || _userProfile is null || !await _pollGate.WaitAsync(0))
        {
            return;
        }

        try
        {
            var tickets = await _ticketMonitorService.PollAsync(_userProfile);
            var openTickets = FilterOpenTickets(tickets);
            await LoadUserDisplayNamesAsync(openTickets.SelectMany(ticket =>
                new[] { ticket.OperatorId, ticket.OpenedById, ticket.ResponsibleId }));
            var comments = await _ticketMonitorService.PollRecentCommentsAsync(
                openTickets.Select(ticket => ticket.Id).ToArray());

            TrackRecentComments(comments);
            _currentTickets = openTickets;
            _currentComments = comments;
            _databaseUnavailable = false;
            RegisterTicketNotifications(openTickets);
            _initialPollCompleted = true;
            UpdateDashboard();
            _notifyIcon.Text = openTickets.Count == 0
                ? "IT Support Monitor: nenhum chamado aberto"
                : $"{AppReleaseInfo.DisplayName}: {openTickets.Count} chamado(s) em aberto";
        }
        catch (Exception exception)
        {
            AppLog.Write(exception);
            _databaseUnavailable = true;
            UpdateDashboard(DatabaseErrorMessages.Describe(exception));
        }
        finally
        {
            _pollGate.Release();
        }
    }

    private async Task LoadUserDisplayNamesAsync(IEnumerable<int> userIds)
    {
        var ids = userIds
            .Where(id => id > 0)
            .Distinct()
            .Except(_userDisplayNames.Keys)
            .ToArray();
        if (ids.Length == 0)
        {
            return;
        }

        var parameterNames = ids.Select((_, index) => $"@userId{index}").ToArray();
        var sql = $"""
            SELECT id, nome
            FROM usuarios
            WHERE id IN ({string.Join(", ", parameterNames)});
            """;
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync();
        await using var command = new MySqlCommand(sql, connection);
        for (var index = 0; index < ids.Length; index++)
        {
            command.Parameters.AddWithValue(parameterNames[index], ids[index]);
        }

        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            var id = reader.GetInt32("id");
            var name = reader.IsDBNull(reader.GetOrdinal("nome")) ? null : reader.GetString("nome");
            if (!string.IsNullOrWhiteSpace(name))
            {
                _userDisplayNames[id] = name.Trim();
            }
        }
    }

    private void RegisterTicketNotifications(IReadOnlyCollection<TicketItem> tickets)
    {
        foreach (var ticket in tickets)
        {
            var isNew = !_observedTicketStatuses.ContainsKey(ticket.Id);
            var statusChanged = _observedTicketStatuses.TryGetValue(ticket.Id, out var previousStatus)
                && previousStatus != ticket.Status;
            _observedTicketStatuses[ticket.Id] = ticket.Status;
            if (!TicketNotificationPolicy.ShouldNotify(_initialPollCompleted, isNew, statusChanged))
            {
                continue;
            }

            var action = TicketActionClassifier.Classify(ticket);
            _notifications.Insert(0, new TicketNotification(
                ticket.Id,
                ticket.Title,
                GetStatusText(ticket.Status),
                action.Reason,
                action.Category,
                DateTime.Now));
            if (_notifications.Count > 30)
            {
                _notifications.RemoveAt(_notifications.Count - 1);
            }

            ShowTicketBalloon(ticket, action);
        }
    }

    private void ShowTicketBalloon(TicketItem ticket, TicketActionInfo action)
    {
        _notifyIcon.BalloonTipTitle = action.Label;
        _notifyIcon.BalloonTipText = $"#{ticket.Id} - {ticket.Title}\n{action.Reason}";
        var priority = TicketPriorityHelper.GetPriorityLevel(ticket.Priority);
        _notifyIcon.ShowBalloonTip(
            priority is TicketPriorityLevel.High or TicketPriorityLevel.Critical ? 7000 : 5000);
    }

    private void TrackRecentComments(IReadOnlyCollection<TicketComment> comments)
    {
        var currentIds = comments.Select(comment => comment.Id).ToHashSet();
        if (_initialPollCompleted)
        {
            foreach (var comment in comments)
            {
                if (!_observedCommentIds.Contains(comment.Id))
                {
                    _unreadCommentIds.Add(comment.Id);
                }
            }
        }

        _observedCommentIds.Clear();
        _observedCommentIds.UnionWith(currentIds);
        _unreadCommentIds.IntersectWith(currentIds);
    }

    private void UpdateDashboard(string? error = null)
    {
        var tickets = _currentTickets.Select(CreateTicketPayload).ToArray();
        var events = _currentTickets
            .Select(ticket => new DashboardEventPayload(
                $"ticket-{ticket.Id}",
                ticket.Id,
                $"#{ticket.Id}",
                "status",
                ticket.Title,
                null,
                GetDashboardStatusText(ticket.Status),
                FormatDashboardAge(ticket.OpenedAt),
                _notifications.Any(notification => notification.TicketId == ticket.Id),
                ticket.Description,
                null,
                null,
                ticket.OpenedAt))
            .Concat(_currentComments.Select(comment => new DashboardEventPayload(
                $"comment-{comment.Id}",
                comment.TicketId,
                $"#{comment.TicketId}",
                "reply",
                comment.TicketTitle,
                null,
                null,
                FormatDashboardAge(comment.CreatedAt),
                _unreadCommentIds.Contains(comment.Id),
                comment.Text,
                comment.Author,
                $"{comment.Author}: {comment.Text}",
                comment.CreatedAt)))
            .OrderByDescending(item => item.CreatedAt)
            .ToArray();

        SendMessage(new
        {
            type = "dashboard",
            tickets,
            events,
            connected = !_databaseUnavailable && _userProfile is not null,
            lastSync = DateTime.Now.ToString("HH:mm"),
            error
        });
    }

    private void SendDashboardError(string message)
    {
        SendMessage(new { type = "ticket-error", message });
    }

    private TicketPayload CreateTicketPayload(TicketItem ticket)
    {
        var priority = TicketPriorityHelper.GetPriorityLevel(ticket.Priority);
        return new TicketPayload(
            ticket.Id,
            ticket.Title,
            ticket.Description,
            ticket.Status switch
            {
                TicketStatus.Open => "open",
                TicketStatus.Pending => "pending",
                _ => "other"
            },
            GetDashboardStatusText(ticket.Status),
            priority switch
            {
                TicketPriorityLevel.Critical => "critical",
                TicketPriorityLevel.High => "high",
                TicketPriorityLevel.Normal => "normal",
                _ => "low"
            },
            GetPriorityText(ticket.Priority),
            FormatUserLabel(ticket.OpenedById, _userDisplayNames),
            FormatUserLabel(ticket.OperatorId, _userDisplayNames),
            FormatUserLabel(ticket.ResponsibleId, _userDisplayNames),
            ticket.OpenedAt == DateTime.MinValue ? "Não informado" : ticket.OpenedAt.ToString("dd/MM/yyyy HH:mm"),
            FormatDashboardAge(ticket.OpenedAt));
    }

    private void MarkTicketRead(int ticketId)
    {
        _notifications.RemoveAll(notification => notification.TicketId == ticketId);
        foreach (var comment in _currentComments.Where(comment => comment.TicketId == ticketId))
        {
            _unreadCommentIds.Remove(comment.Id);
        }
        UpdateDashboard();
    }

    private void OpenTicket(int ticketId, string? requestId)
    {
        var ticket = _currentTickets.FirstOrDefault(item => item.Id == ticketId);
        if (ticket is null)
        {
            Respond(requestId, false, error: "Este chamado não está mais disponível.");
            return;
        }

        Respond(requestId, true, new { ticket = CreateTicketPayload(ticket) });
    }

    private async Task CheckForUpdatesAsync(string? requestId)
    {
        var checker = CreateUpdateChecker();
        var result = await checker.CheckAsync();
        Respond(requestId, true, new
        {
            hasUpdate = result.HasUpdate,
            currentVersion = result.CurrentVersion,
            latestVersion = result.LatestVersion,
            releaseNotes = result.ReleaseNotes,
            message = result.Message
        });
    }

    private async Task InstallUpdateAsync(string? requestId)
    {
        var checker = CreateUpdateChecker();
        var update = await checker.CheckAsync();
        if (!update.HasUpdate)
        {
            Respond(requestId, false, error: update.Message);
            return;
        }

        var installerPath = await checker.DownloadInstallerAsync(update);
        AppUpdateChecker.LaunchInstaller(installerPath);
        Respond(requestId, true, new { started = true });
        ExitApplication();
    }

    private AppUpdateChecker CreateUpdateChecker()
    {
        return new AppUpdateChecker(
            AppReleaseInfo.ManifestUrl(_configuration),
            AppReleaseInfo.CurrentVersion,
            _updateHttpClient);
    }

    private void Respond(string? requestId, bool ok, object? data = null, string? error = null)
    {
        if (string.IsNullOrWhiteSpace(requestId))
        {
            return;
        }

        SendMessage(new { type = "response", requestId, ok, data, error });
    }

    private void SendMessage<T>(T message)
    {
        if (IsDisposed || _webView.CoreWebView2 is not { } core)
        {
            return;
        }

        core.PostWebMessageAsJson(JsonSerializer.Serialize(message, JsonOptions));
    }

    private static string? ReadString(JsonElement root, string name)
    {
        return root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
    }

    private static int ReadInt32(JsonElement root, string name)
    {
        if (root.TryGetProperty(name, out var value) && value.TryGetInt32(out var result) && result > 0)
        {
            return result;
        }

        throw new InvalidOperationException("A solicitação contém um identificador de chamado inválido.");
    }

    private static bool ReadBoolean(JsonElement root, string name)
    {
        return root.TryGetProperty(name, out var value)
            && value.ValueKind is JsonValueKind.True or JsonValueKind.False
            && value.GetBoolean();
    }

    private void EnsureAuthenticated()
    {
        if (_userProfile is null || _ticketMonitorService is null)
        {
            throw new InvalidOperationException("Entre na sua conta para acessar os chamados.");
        }
    }

    private void BeginWindowDrag()
    {
        if (WindowState != FormWindowState.Normal)
        {
            return;
        }

        ReleaseCapture();
        SendMessage(Handle, WmNcLButtonDown, (IntPtr)HtCaption, IntPtr.Zero);
    }

    private void SendWindowState()
    {
        var state = WindowState switch
        {
            FormWindowState.Maximized => "maximized",
            FormWindowState.Minimized => "minimized",
            _ => "normal"
        };
        if (state == _lastReportedWindowState
            && _dashboardOpen == _lastReportedDashboardOpen
            && _monitorAlwaysOnTop == _lastReportedAlwaysOnTop)
        {
            return;
        }
        _lastReportedWindowState = state;
        _lastReportedDashboardOpen = _dashboardOpen;
        _lastReportedAlwaysOnTop = _monitorAlwaysOnTop;
        SendMessage(new
        {
            type = "window-state",
            state,
            dashboardOpen = _dashboardOpen,
            alwaysOnTop = _monitorAlwaysOnTop
        });
    }

    private void ShowMonitorWindow()
    {
        _dashboardOpen = false;
        TopMost = false;
        WindowState = FormWindowState.Normal;
        MinimumSize = new Size(374, 504);
        Size = new Size(374, 504);
        var workingArea = Screen.FromControl(this).WorkingArea;
        Location = new Point(
            Math.Max(workingArea.Left, workingArea.Right - Width - 18),
            Math.Max(workingArea.Top, workingArea.Bottom - Height - 18));
        TopMost = _monitorAlwaysOnTop;
        ShowInTaskbar = true;
        SendWindowState();
    }

    private void ShowDashboardWindow()
    {
        _dashboardOpen = true;
        TopMost = false;
        MinimumSize = new Size(760, 540);
        ShowInTaskbar = true;
        WindowState = FormWindowState.Maximized;
        SendWindowState();
    }

    private void ShowLoginWindow()
    {
        _dashboardOpen = false;
        TopMost = false;
        WindowState = FormWindowState.Normal;
        MinimumSize = new Size(452, 520);
        ClientSize = new Size(452, 520);
        ShowInTaskbar = true;
        SendWindowState();
    }

    private void HandleFormClosing(object? sender, FormClosingEventArgs eventArgs)
    {
        if (_allowApplicationExit || eventArgs.CloseReason == CloseReason.WindowsShutDown)
        {
            return;
        }

        eventArgs.Cancel = true;
        if (_dashboardOpen && _userProfile is not null)
        {
            ShowMonitorWindow();
            return;
        }

        ShowInTaskbar = false;
        Hide();
    }

    private void ShowMainWindow()
    {
        if (WindowState == FormWindowState.Minimized)
        {
            WindowState = FormWindowState.Normal;
        }
        ShowInTaskbar = true;
        Show();
        if (_userProfile is not null)
        {
            if (_dashboardOpen)
            {
                ShowDashboardWindow();
            }
            else
            {
                ShowMonitorWindow();
            }
        }
        BringToFront();
        Activate();
    }

    private void ExitApplication()
    {
        _allowApplicationExit = true;
        _pollTimer.Stop();
        _notifyIcon.Visible = false;
        Close();
    }

    protected override void WndProc(ref Message message)
    {
        if (message.Msg == WmNcHitTest && WindowState == FormWindowState.Normal)
        {
            var point = PointToClient(Cursor.Position);
            var left = point.X <= ResizeGrip;
            var right = point.X >= ClientSize.Width - ResizeGrip;
            var top = point.Y <= ResizeGrip;
            var bottom = point.Y >= ClientSize.Height - ResizeGrip;
            var hit = (left, right, top, bottom) switch
            {
                (true, _, true, _) => HtTopLeft,
                (_, true, true, _) => HtTopRight,
                (true, _, _, true) => HtBottomLeft,
                (_, true, _, true) => HtBottomRight,
                (true, _, _, _) => HtLeft,
                (_, true, _, _) => HtRight,
                (_, _, true, _) => HtTop,
                (_, _, _, true) => HtBottom,
                _ => 0
            };
            if (hit != 0)
            {
                message.Result = (IntPtr)hit;
                return;
            }
        }

        base.WndProc(ref message);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _pollTimer.Dispose();
            _notifyIcon.Dispose();
            _webView.Dispose();
            _pollGate.Dispose();
            _updateHttpClient.Dispose();
        }

        base.Dispose(disposing);
    }

    [DllImport("user32.dll")]
    private static extern bool ReleaseCapture();

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr handle, int message, IntPtr wParam, IntPtr lParam);

    public static List<TicketItem> FilterOpenTickets(IEnumerable<TicketItem> tickets)
    {
        return tickets
            .Where(ticket => ticket.Status is TicketStatus.Open or TicketStatus.Pending)
            .OrderBy(ticket => ticket.Id)
            .ToList();
    }

    public static string FormatUserLabel(int userId, IReadOnlyDictionary<int, string>? displayNames = null)
    {
        if (userId <= 0)
        {
            return "Não informado";
        }

        return displayNames is not null
            && displayNames.TryGetValue(userId, out var displayName)
            && !string.IsNullOrWhiteSpace(displayName)
                ? displayName.Trim()
                : $"ID {userId}";
    }

    private static string GetPriorityText(int priority)
    {
        return TicketPriorityHelper.GetPriorityLevel(priority) switch
        {
            TicketPriorityLevel.Critical => "Crítica",
            TicketPriorityLevel.High => "Alta",
            TicketPriorityLevel.Normal => "Média",
            _ => "Baixa"
        };
    }

    private static string GetStatusText(TicketStatus status)
    {
        return status switch
        {
            TicketStatus.Open => "Em andamento",
            TicketStatus.Pending => "Aguardando",
            TicketStatus.Resolved => "Resolvido",
            TicketStatus.Closed => "Fechado",
            _ => "Desconhecido"
        };
    }

    private static string GetDashboardStatusText(TicketStatus status)
    {
        return status switch
        {
            TicketStatus.Open => "Em andamento",
            TicketStatus.Pending => "Aguardando",
            TicketStatus.Resolved => "Resolvido",
            TicketStatus.Closed => "Fechado",
            _ => "Na fila"
        };
    }

    private static string FormatDashboardAge(DateTime date)
    {
        if (date == DateTime.MinValue)
        {
            return "Data não informada";
        }

        var age = DateTime.Now - date;
        if (age.TotalMinutes < 1) return "agora";
        if (age.TotalHours < 1) return $"há {Math.Max(1, (int)age.TotalMinutes)} min";
        if (age.TotalDays < 1) return $"há {Math.Max(1, (int)age.TotalHours)} h";
        return $"há {(int)age.TotalDays} d";
    }
}
