using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Net.Http;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using Timer = System.Windows.Forms.Timer;

namespace TicketAlert;

public partial class Form1 : Form
{
    private static readonly string UiFontFamily = ResolveUiFontFamily();
    private readonly NotifyIcon _notifyIcon;
    private readonly Timer _pollTimer;
    private readonly ITicketMonitorSource _ticketMonitorService;
    private readonly AppConfiguration _configuration;
    private readonly string _connectionString;
    private readonly Dictionary<int, TicketStatus> _observedTicketStatuses = new();
    private readonly List<TicketNotification> _notifications = new();
    private readonly HashSet<long> _observedCommentIds = new();
    private readonly HashSet<long> _unreadCommentIds = new();
    private bool _hasCompletedInitialPoll;
    private readonly ListView _ticketListView;
    private readonly FlowLayoutPanel _ticketCardsPanel;
    private readonly Label _statusLabel;
    private readonly Label _connectionLabel;
    private readonly Label _lastUpdateLabel;
    private readonly TextBox _searchBox;
    private readonly Dictionary<int, string> _userDisplayNames = new();
    private readonly Panel _detailPanel;
    private readonly Panel _detailMetricsPanel;
    private readonly Panel _detailTrendPanel;
    private readonly Panel _headerPanel;
    private readonly Panel _searchSurface;
    private readonly Label _detailTitle;
    private readonly Label _detailMeta;
    private readonly Label _detailStatusBadge;
    private readonly Label _detailPriorityBadge;
    private readonly TextBox _detailDescription;
    private readonly Button _detailActionButton;
    private readonly Button _settingsButton;
    private readonly Button _menuToggleButton;
    private readonly Button _notificationButton;
    private readonly Button _clearSearchButton;
    private readonly Panel _menuPanel;
    private readonly Panel _notificationPanel;
    private readonly Button _logoutButton;
    private UiThemeMode _themeMode = UiThemeMode.Light;
    private List<TicketItem> _currentDisplayedTickets = new();
    private List<TicketComment> _currentComments = new();
    private readonly FlowLayoutPanel _priorityFilter;
    private readonly List<Button> _priorityFilterButtons = new();
    private readonly Button _refreshButton;
    private readonly Panel _ticketModalOverlay;
    private readonly WebView2 _dashboardWebView;
    private UserProfile? _userProfile;
    private bool _darkTheme = false;
    private bool _dashboardReady;
    private bool _allowApplicationExit;
    private bool _databaseUnavailable;
    private readonly SemaphoreSlim _pollGate = new(1, 1);
    public bool LogoutRequested { get; private set; }
    private DateTime _lastUpdate = DateTime.Now;
    private string _selectedPriorityFilter = "Todas";
    private readonly Color _bgColor = Color.FromArgb(242, 242, 247);
    private readonly Color _panelColor = Color.White;
    private readonly Color _mutedColor = Color.FromArgb(110, 110, 115);
    private readonly Color _textColor = Color.FromArgb(28, 28, 30);
    private readonly Color _primaryColor = Color.FromArgb(0, 122, 255);
    private readonly Color _successColor = Color.FromArgb(52, 199, 89);
    private readonly Color _dangerColor = Color.FromArgb(255, 59, 48);
    private readonly Color _warningColor = Color.FromArgb(255, 149, 0);

    private static string ResolveUiFontFamily()
    {
        return FontFamily.Families.Any(family => family.Name == "Segoe UI Variable Text")
            ? "Segoe UI Variable Text"
            : "Segoe UI";
    }

    private sealed class BufferedPanel : Panel
    {
        public BufferedPanel()
        {
            DoubleBuffered = true;
            ResizeRedraw = true;
        }
    }

    private sealed class BufferedFlowLayoutPanel : FlowLayoutPanel
    {
        public BufferedFlowLayoutPanel()
        {
            DoubleBuffered = true;
            ResizeRedraw = true;
        }
    }

    // Simple design-time implementation to avoid touching databases or network while the designer instantiates the form.
    private sealed class DesignTimeTicketMonitorService : ITicketMonitorSource
    {
        public Task<List<TicketItem>> PollAsync(UserProfile? userProfile = null)
        {
            return Task.FromResult(new List<TicketItem>());
        }
    }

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
        string? Preview,
        DateTime CreatedAt);

    private static Font UiFont(float size, FontStyle style = FontStyle.Regular)
    {
        return new Font(UiFontFamily, size, style, GraphicsUnit.Point);
    }

    private static void ApplyRoundedSurface(Control control, int radius, Color borderColor)
    {
        void UpdateRegion(object? _, EventArgs __)
        {
            if (control.ClientSize.Width <= 0 || control.ClientSize.Height <= 0)
            {
                return;
            }

            using var path = CreateRoundedPath(new Rectangle(Point.Empty, control.ClientSize), radius);
            control.Region = new Region(path);
        }

        control.Resize += UpdateRegion;
        control.Paint += (_, eventArgs) =>
        {
            eventArgs.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var path = CreateRoundedPath(new Rectangle(0, 0, control.Width - 1, control.Height - 1), radius);
            using var pen = new Pen(borderColor, 1F);
            eventArgs.Graphics.DrawPath(pen, path);
        };
        UpdateRegion(null, EventArgs.Empty);
    }

    private static GraphicsPath CreateRoundedPath(Rectangle bounds, int radius)
    {
        var diameter = radius * 2;
        var path = new GraphicsPath();
        path.AddArc(bounds.X, bounds.Y, diameter, diameter, 180, 90);
        path.AddArc(bounds.Right - diameter, bounds.Y, diameter, diameter, 270, 90);
        path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
        path.AddArc(bounds.X, bounds.Bottom - diameter, diameter, diameter, 90, 90);
        path.CloseFigure();
        return path;
    }

    public Form1(UserProfile? userProfile = null, string? connectionString = null)
    {
        InitializeComponent();

        var isDesignTime = LicenseManager.UsageMode == LicenseUsageMode.Designtime;

        // Initialize runtime-only services and configuration only when not in the WinForms designer.
        if (!isDesignTime)
        {
            _configuration = LoadConfiguration();
            _connectionString = !string.IsNullOrWhiteSpace(connectionString)
                ? connectionString
                : _configuration.GetMySqlConnectionString();

            _userProfile = userProfile;
            _ticketMonitorService = new MySqlTicketMonitorService(_connectionString);
        }
        else
        {
            // Provide safe defaults so the designer can instantiate the form and render UI only.
            _configuration = AppConfiguration.Empty();
            _connectionString = connectionString ?? string.Empty;
            _userProfile = userProfile;
            _ticketMonitorService = new DesignTimeTicketMonitorService();
        }

        Text = AppReleaseInfo.DisplayName;
        ClientSize = new Size(460, 650);
        StartPosition = FormStartPosition.Manual;
        BackColor = _bgColor;
        FormBorderStyle = FormBorderStyle.Sizable;
        MaximizeBox = true;
        MinimumSize = new Size(420, 560);
        ShowInTaskbar = true;
        Visible = true;
        WindowState = FormWindowState.Normal;
        PositionWindowBottomRight();
        FormClosing += HandleFormClosing;

        _configuration = LoadConfiguration();
        _connectionString = !string.IsNullOrWhiteSpace(connectionString)
            ? connectionString
            : _configuration.GetMySqlConnectionString();

        _userProfile = userProfile;
        _ticketMonitorService = new MySqlTicketMonitorService(_connectionString);

        var rootPanel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            BackColor = _bgColor,
            Padding = new Padding(16),
            ColumnCount = 1,
            RowCount = 3
        };
        rootPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        rootPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 96F));
        rootPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 82F));
        rootPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        _headerPanel = new BufferedPanel
        {
            Dock = DockStyle.Fill,
            Height = 96,
            BackColor = _panelColor,
            BorderStyle = BorderStyle.None,
            Padding = new Padding(12, 8, 12, 8),
            Margin = new Padding(0, 0, 0, 8)
        };
        ApplyRoundedSurface(_headerPanel, 16, Color.FromArgb(229, 229, 234));

        var iconLabel = new Label
        {
            Text = "●",
            Font = UiFont(16F, FontStyle.Bold),
            ForeColor = _successColor,
            AutoSize = true,
            Location = new Point(0, 16)
        };

        var titleLabel = new Label
        {
            Text = AppReleaseInfo.DisplayName,
            Font = UiFont(15F, FontStyle.Bold),
            ForeColor = _textColor,
            AutoSize = true,
            Location = new Point(24, 10)
        };

        var subtitleLabel = new Label
        {
            Text = "Monitoramento de chamados",
            Font = UiFont(8.5F),
            ForeColor = _mutedColor,
            AutoSize = true,
            Location = new Point(24, 36)
        };

        _connectionLabel = new Label
        {
            Text = "● Conectado",
            Font = UiFont(9F),
            ForeColor = _successColor,
            BackColor = Color.FromArgb(232, 247, 236),
            AutoSize = true,
            Padding = new Padding(6, 2, 6, 2),
            Location = new Point(8, 4)
        };
        ApplyRoundedSurface(_connectionLabel, 8, Color.FromArgb(205, 231, 212));

        var userLabel = new Label
        {
            Text = _userProfile is null ? "Usuário: não autenticado" : $"Usuário: {_userProfile.Username}",
            Font = UiFont(9F),
            ForeColor = _textColor,
            AutoSize = true,
            Location = new Point(8, 25)
        };

        _refreshButton = new Button
        {
            Text = "Atualizar",
            Width = 92,
            Height = 34,
            Location = new Point(0, 0),
            BackColor = _primaryColor,
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = UiFont(9F),
            Cursor = Cursors.Hand
        };
        _settingsButton = new Button
        {
            Text = "Config",
            Width = 92,
            Height = 34,
            Location = new Point(0, 0),
            BackColor = Color.FromArgb(38, 38, 40),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = UiFont(9F),
            Cursor = Cursors.Hand
        };
        _refreshButton.FlatAppearance.BorderSize = 0;
        ApplyRoundedSurface(_refreshButton, 11, Color.FromArgb(0, 122, 255));
        _refreshButton.MouseEnter += (_, _) => _refreshButton.BackColor = Color.FromArgb(0, 105, 220);
        _refreshButton.MouseLeave += (_, _) => _refreshButton.BackColor = _primaryColor;
        _refreshButton.MouseDown += (_, _) => _refreshButton.BackColor = Color.FromArgb(0, 88, 185);
        _refreshButton.MouseUp += (_, _) => _refreshButton.BackColor = Color.FromArgb(0, 105, 220);
        _refreshButton.Click += async (_, _) => await PollAndNotifyAsync();

        _settingsButton.FlatAppearance.BorderSize = 0;
        ApplyRoundedSurface(_settingsButton, 11, Color.FromArgb(80, 80, 85));
        _settingsButton.MouseEnter += (_, _) => _settingsButton.BackColor = Color.FromArgb(66, 66, 70);
        _settingsButton.MouseLeave += (_, _) => _settingsButton.BackColor = Color.FromArgb(38, 38, 40);
        _settingsButton.MouseDown += (_, _) => _settingsButton.BackColor = Color.FromArgb(55, 55, 60);
        _settingsButton.MouseUp += (_, _) => _settingsButton.BackColor = Color.FromArgb(66, 66, 70);
        _settingsButton.Click += async (_, _) => await OpenSettingsMenuAsync();

        var headerContent = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = Color.Transparent,
            Margin = new Padding(0),
            Padding = new Padding(0)
        };
        headerContent.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        headerContent.RowStyles.Add(new RowStyle(SizeType.Percent, 60F));
        headerContent.RowStyles.Add(new RowStyle(SizeType.Percent, 40F));

        var headerTop = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = Color.Transparent,
            Margin = new Padding(0),
            Padding = new Padding(0)
        };
        headerTop.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 46F));
        headerTop.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 54F));

        var brandPanel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = Color.Transparent,
            Margin = new Padding(0),
            Padding = new Padding(0)
        };
        brandPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 20F));
        brandPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        brandPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        iconLabel.Text = "●";
        iconLabel.Name = "ConnectionIndicator";
        iconLabel.Font = UiFont(12F, FontStyle.Bold);
        iconLabel.ForeColor = _successColor;
        iconLabel.TextAlign = ContentAlignment.MiddleLeft;
        iconLabel.Dock = DockStyle.Fill;

        var brandTextPanel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = Color.Transparent,
            Margin = new Padding(0),
            Padding = new Padding(0)
        };
        brandTextPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        brandTextPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 58F));
        brandTextPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 42F));

        titleLabel.Text = AppReleaseInfo.DisplayName;
        titleLabel.Font = UiFont(13F, FontStyle.Bold);
        titleLabel.ForeColor = _textColor;
        titleLabel.AutoSize = false;
        titleLabel.AutoEllipsis = true;
        titleLabel.Dock = DockStyle.Fill;
        titleLabel.TextAlign = ContentAlignment.MiddleLeft;
        titleLabel.Margin = new Padding(0);

        subtitleLabel.Text = "Monitoramento de chamados";
        subtitleLabel.Name = "BrandSubtitle";
        subtitleLabel.Font = UiFont(8F);
        subtitleLabel.ForeColor = _mutedColor;
        subtitleLabel.AutoSize = false;
        subtitleLabel.Dock = DockStyle.Fill;
        subtitleLabel.TextAlign = ContentAlignment.MiddleLeft;
        subtitleLabel.Margin = new Padding(0);

        brandTextPanel.Controls.Add(titleLabel, 0, 0);
        brandTextPanel.Controls.Add(subtitleLabel, 0, 1);
        brandPanel.Controls.Add(iconLabel, 0, 0);
        brandPanel.Controls.Add(brandTextPanel, 1, 0);

        _connectionLabel.Text = "● Conectado";
        _connectionLabel.Name = "ConnectionLabel";
        _connectionLabel.Font = UiFont(8F, FontStyle.Bold);
        _connectionLabel.AutoSize = true;
        _connectionLabel.Padding = new Padding(7, 4, 7, 4);
        _connectionLabel.Margin = new Padding(2, 3, 2, 3);
        ApplyRoundedSurface(_connectionLabel, 11, Color.FromArgb(213, 239, 220));

        userLabel.Text = _userProfile is null ? "Convidado" : _userProfile.Username;
        userLabel.Name = "UserLabel";
        userLabel.Font = UiFont(8.5F);
        userLabel.ForeColor = _mutedColor;
        userLabel.AutoSize = false;
        userLabel.Width = 52;
        userLabel.Height = 28;
        userLabel.TextAlign = ContentAlignment.MiddleCenter;
        userLabel.AccessibleName = "Usuário";
        userLabel.Margin = new Padding(0, 3, 0, 3);

        _menuToggleButton = new Button
        {
            Text = "☰",
            Width = 34,
            Height = 30,
            BackColor = Color.FromArgb(248, 248, 250),
            ForeColor = _textColor,
            FlatStyle = FlatStyle.Flat,
            Font = UiFont(13F, FontStyle.Bold),
            Cursor = Cursors.Hand,
            Margin = new Padding(2, 2, 0, 2),
            AccessibleName = "Abrir menu"
        };
        _menuToggleButton.FlatAppearance.BorderSize = 0;
        ApplyRoundedSurface(_menuToggleButton, 11, Color.FromArgb(229, 229, 234));

        _menuPanel = new Panel
        {
            Width = 142,
            Height = 148,
            BackColor = Color.White,
            BorderStyle = BorderStyle.FixedSingle,
            Anchor = AnchorStyles.Top | AnchorStyles.Right,
            Location = new Point(ClientSize.Width - 158, 92),
            Visible = false,
            Padding = new Padding(8),
            TabStop = true
        };

        _logoutButton = new Button
        {
            Text = "Sair",
            Dock = DockStyle.Top,
            Height = 36,
            BackColor = Color.FromArgb(220, 38, 38),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = UiFont(9F),
            Cursor = Cursors.Hand
        };
        _logoutButton.FlatAppearance.BorderSize = 0;
        _logoutButton.Click += (_, _) => Logout();

        _refreshButton.Dock = DockStyle.Top;
        _refreshButton.Height = 36;
        _refreshButton.Margin = new Padding(0, 0, 0, 4);
        _settingsButton.Dock = DockStyle.Top;
        _settingsButton.Height = 36;
        _settingsButton.Margin = new Padding(0, 0, 0, 4);
        _menuPanel.Controls.Add(_logoutButton);
        _menuPanel.Controls.Add(_refreshButton);
        _menuPanel.Controls.Add(_settingsButton);

        _notificationButton = new Button
        {
            Text = "Sino 0",
            Width = 58,
            Height = 30,
            BackColor = Color.FromArgb(248, 248, 250),
            ForeColor = _textColor,
            FlatStyle = FlatStyle.Flat,
            Font = UiFont(8F, FontStyle.Bold),
            Cursor = Cursors.Hand,
            Margin = new Padding(2, 2, 0, 2),
            AccessibleName = "Notificações"
        };
        _notificationButton.FlatAppearance.BorderSize = 0;
        ApplyRoundedSurface(_notificationButton, 11, Color.FromArgb(229, 229, 234));
        _notificationButton.Click += (_, _) => ToggleNotificationPanel();

        var actionsPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            BackColor = Color.Transparent,
            Margin = new Padding(0),
            Padding = new Padding(0)
        };
        actionsPanel.Controls.Add(_menuToggleButton);
        actionsPanel.Controls.Add(_notificationButton);
        actionsPanel.Controls.Add(_connectionLabel);

        headerTop.Controls.Add(brandPanel, 0, 0);
        headerTop.Controls.Add(actionsPanel, 1, 0);

        _statusLabel = new Label
        {
            Name = "StatusLabel",
            Dock = DockStyle.Fill,
            Text = "Monitoramento ativo",
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true,
            Font = UiFont(8F),
            ForeColor = _mutedColor,
            BackColor = Color.Transparent,
            Margin = new Padding(0),
            Padding = new Padding(0)
        };

        _lastUpdateLabel = new Label
        {
            Name = "LastUpdateLabel",
            Dock = DockStyle.Fill,
            Text = "Atualizado " + DateTime.Now.ToString("HH:mm:ss"),
            TextAlign = ContentAlignment.MiddleRight,
            AutoEllipsis = true,
            Font = UiFont(8F),
            ForeColor = _mutedColor,
            BackColor = Color.Transparent,
            Margin = new Padding(0),
            Padding = new Padding(0)
        };

        var headerInfo = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 1,
            BackColor = Color.Transparent,
            Margin = new Padding(0),
            Padding = new Padding(0)
        };
        headerInfo.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55F));
        headerInfo.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 56F));
        headerInfo.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 32F));
        headerInfo.Controls.Add(_statusLabel, 0, 0);
        headerInfo.Controls.Add(userLabel, 1, 0);
        headerInfo.Controls.Add(_lastUpdateLabel, 2, 0);
        headerContent.Controls.Add(headerTop, 0, 0);
        headerContent.Controls.Add(headerInfo, 0, 1);
        _headerPanel.Controls.Add(headerContent);

        var toolbarPanel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Height = 82,
            BackColor = Color.Transparent,
            ColumnCount = 1,
            RowCount = 2,
            Padding = new Padding(0, 0, 0, 2),
            Margin = new Padding(0, 0, 0, 8)
        };
        toolbarPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        toolbarPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 38F));
        toolbarPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 38F));

        _searchSurface = new BufferedPanel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.White,
            Padding = new Padding(9, 3, 7, 3),
            Margin = new Padding(0, 0, 0, 4)
        };
        ApplyRoundedSurface(_searchSurface, 12, Color.FromArgb(209, 209, 214));

        var searchIcon = new Label
        {
            Text = "⌕",
            Dock = DockStyle.Left,
            Width = 26,
            Font = UiFont(14F),
            ForeColor = _mutedColor,
            TextAlign = ContentAlignment.MiddleCenter,
            Margin = new Padding(0)
        };

        _clearSearchButton = new Button
        {
            Text = "×",
            Dock = DockStyle.Right,
            Width = 24,
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.White,
            ForeColor = _mutedColor,
            Font = UiFont(13F),
            Visible = false,
            Cursor = Cursors.Hand,
            AccessibleName = "Limpar busca",
            Margin = new Padding(0)
        };
        _clearSearchButton.FlatAppearance.BorderSize = 0;

        _searchBox = new TextBox
        {
            Dock = DockStyle.Fill,
            BorderStyle = BorderStyle.None,
            BackColor = Color.White,
            ForeColor = _textColor,
            Font = UiFont(9F),
            PlaceholderText = "Pesquisar por ID, título ou usuário...",
            Margin = new Padding(0, 7, 0, 0)
        };
        var searchBox = _searchBox;
        var clearSearchButton = _clearSearchButton;
        clearSearchButton.Click += (_, _) => searchBox.Clear();
        searchBox.TextChanged += (_, _) =>
        {
            clearSearchButton.Visible = searchBox.Text.Length > 0;
            RefreshTicketListFromCurrentCollection();
        };
        searchBox.Enter += (_, _) =>
        {
            _searchSurface.BackColor = Color.FromArgb(250, 252, 255);
            searchBox.BackColor = _searchSurface.BackColor;
            clearSearchButton.BackColor = _searchSurface.BackColor;
        };
        searchBox.Leave += (_, _) =>
        {
            _searchSurface.BackColor = _darkTheme ? Color.FromArgb(58, 58, 60) : Color.White;
            searchBox.BackColor = _searchSurface.BackColor;
            clearSearchButton.BackColor = _searchSurface.BackColor;
        };

        _searchSurface.Controls.Add(_searchBox);
        _searchSurface.Controls.Add(_clearSearchButton);
        _searchSurface.Controls.Add(searchIcon);

        _priorityFilter = new BufferedFlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = Color.FromArgb(235, 235, 240),
            Padding = new Padding(3),
            Margin = new Padding(0),
            AccessibleName = "Filtrar por prioridade"
        };
        ApplyRoundedSurface(_priorityFilter, 12, Color.FromArgb(235, 235, 240));

        foreach (var priority in new[] { "Todas", "Crítica", "Alta", "Média", "Baixa" })
        {
            var filterButton = new Button
            {
                Text = priority,
                Tag = priority,
                Width = priority switch
                {
                    "Todas" => 58,
                    "Crítica" => 62,
                    "Alta" => 50,
                    "Média" => 58,
                    _ => 54
                },
                Height = 28,
                FlatStyle = FlatStyle.Flat,
                Font = UiFont(8F),
                ForeColor = _mutedColor,
                BackColor = _priorityFilter.BackColor,
                Cursor = Cursors.Hand,
                Margin = new Padding(1, 0, 1, 0),
                AccessibleRole = AccessibleRole.RadioButton
            };
            filterButton.FlatAppearance.BorderSize = 0;
            ApplyRoundedSurface(filterButton, 9, Color.FromArgb(0, 0, 0, 0));
            filterButton.Click += (_, _) =>
            {
                _selectedPriorityFilter = (string)filterButton.Tag!;
                StylePriorityFilterButtons();
                RefreshTicketListFromCurrentCollection();
            };
            _priorityFilterButtons.Add(filterButton);
            _priorityFilter.Controls.Add(filterButton);
        }
        StylePriorityFilterButtons();

        toolbarPanel.Controls.Add(_searchSurface, 0, 0);
        toolbarPanel.Controls.Add(_priorityFilter, 0, 1);

        var gridContainer = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = _bgColor,
            Padding = new Padding(0, 8, 0, 0)
        };

        _ticketListView = new ListView
        {
            Dock = DockStyle.Fill,
            View = View.Details,
            FullRowSelect = true,
            GridLines = false,
            HideSelection = false,
            MultiSelect = false,
            BorderStyle = BorderStyle.None,
            HeaderStyle = ColumnHeaderStyle.Clickable,
            LabelEdit = false,
            BackColor = _panelColor,
            ForeColor = _textColor,
            Font = new Font("Segoe UI", 10F),
            UseCompatibleStateImageBehavior = false
        };
        _ticketListView.Columns.Add("ID", 70, HorizontalAlignment.Left);
        _ticketListView.Columns.Add("Título", 420, HorizontalAlignment.Left);
        _ticketListView.Columns.Add("Prioridade", 120, HorizontalAlignment.Left);
        _ticketListView.Columns.Add("Fila", 120, HorizontalAlignment.Left);
        _ticketListView.Columns.Add("Responsável", 110, HorizontalAlignment.Left);
        _ticketListView.Columns.Add("Abertura", 130, HorizontalAlignment.Left);
        _ticketListView.Columns.Add("Ação", 70, HorizontalAlignment.Center);
        _ticketListView.DoubleClick += (_, _) => OpenSelectedTicketDetails();
        _ticketListView.SelectedIndexChanged += (_, _) => UpdateSelectedTicketDetails();
        _ticketListView.Resize += (_, _) => ConfigureTicketColumns();

        _ticketCardsPanel = new BufferedFlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            Padding = new Padding(4, 4, 4, 4),
            BackColor = _bgColor,
            Margin = new Padding(0)
        };
        _ticketCardsPanel.Resize += (_, _) => ResizeTicketCards();

        _detailPanel = new Panel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(14),
            BackColor = _panelColor,
            BorderStyle = BorderStyle.None,
            AutoScroll = true
        };
        ApplyRoundedSurface(_detailPanel, 16, Color.FromArgb(220, 209, 209, 214));

        var detailHeader = new Label
        {
            Text = "Detalhes do chamado",
            AutoSize = true,
            Font = UiFont(12F, FontStyle.Bold),
            ForeColor = _textColor,
            Location = new Point(14, 12)
        };

        _detailTitle = new Label
        {
            Text = "Selecione um chamado",
            AutoSize = true,
            MaximumSize = new Size(260, 0),
            Font = UiFont(12F, FontStyle.Bold),
            ForeColor = _textColor,
            Location = new Point(14, 42)
        };

        _detailStatusBadge = CreateBadge("Aberto", GetStatusColor(TicketStatus.Open), Color.White);
        _detailStatusBadge.Location = new Point(14, 90);

        _detailPriorityBadge = CreateBadge("Alta", GetPriorityColor(TicketPriorityLevel.High), Color.White);
        _detailPriorityBadge.Location = new Point(110, 90);

        _detailMetricsPanel = new FlowLayoutPanel
        {
            Location = new Point(14, 130),
            Width = 250,
            Height = 112,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            AutoScroll = false,
            BackColor = Color.Transparent
        };

        _detailMetricsPanel.Controls.Add(CreateMetricTile("Abertos", "0", Color.FromArgb(59, 130, 246)));
        _detailMetricsPanel.Controls.Add(CreateMetricTile("Pendentes", "0", Color.FromArgb(245, 158, 11)));
        _detailMetricsPanel.Controls.Add(CreateMetricTile("Críticos", "0", Color.FromArgb(239, 68, 68)));

        _detailTrendPanel = new Panel
        {
            Location = new Point(14, 232),
            Width = 250,
            Height = 100,
            BackColor = Color.FromArgb(15, 23, 42),
            BorderStyle = BorderStyle.None
        };
        ApplyRoundedSurface(_detailTrendPanel, 12, Color.FromArgb(220, 209, 209, 214));
        _detailTrendPanel.Paint += (_, e) => DrawMiniTrendChart(e.Graphics, _currentDisplayedTickets);

        _detailMeta = new Label
        {
            AutoSize = true,
            MaximumSize = new Size(250, 0),
            Font = UiFont(10F),
            ForeColor = _mutedColor,
            Location = new Point(14, 346),
            Text = "Selecione um item na lista"
        };

        _detailDescription = new TextBox
        {
            Multiline = true,
            ReadOnly = true,
            BorderStyle = BorderStyle.None,
            ScrollBars = ScrollBars.Vertical,
            BackColor = _bgColor,
            ForeColor = _textColor,
            Font = UiFont(10F),
            Width = 250,
            Height = 120,
            Location = new Point(14, 390),
            Text = "Nenhum chamado selecionado."
        };

        _detailActionButton = new Button
        {
            Text = "Abrir detalhes",
            Width = 180,
            Height = 38,
            Location = new Point(14, 520),
            FlatStyle = FlatStyle.Flat,
            BackColor = _primaryColor,
            ForeColor = Color.White,
            Font = UiFont(10F, FontStyle.Bold),
            Enabled = false
        };
        _detailActionButton.FlatAppearance.BorderSize = 0;
        ApplyRoundedSurface(_detailActionButton, 11, Color.FromArgb(0, 122, 255));
        _detailActionButton.Click += (_, _) => OpenSelectedTicketDetails();
        SetButtonStyle(_detailActionButton, _primaryColor, Color.White, Color.FromArgb(29, 78, 216));

        _detailPanel.Controls.Add(detailHeader);
        _detailPanel.Controls.Add(_detailTitle);
        _detailPanel.Controls.Add(_detailStatusBadge);
        _detailPanel.Controls.Add(_detailPriorityBadge);
        _detailPanel.Controls.Add(_detailMetricsPanel);
        _detailPanel.Controls.Add(_detailTrendPanel);
        _detailPanel.Controls.Add(_detailMeta);
        _detailPanel.Controls.Add(_detailDescription);
        _detailPanel.Controls.Add(_detailActionButton);
        _detailTitle.Text = "◎  Selecione um chamado para visualizar os detalhes";
        _detailPanel.Resize += (_, _) =>
        {
            var contentWidth = Math.Max(220, _detailPanel.ClientSize.Width - _detailPanel.Padding.Horizontal);
            var contentHeight = Math.Max(260, _detailPanel.ClientSize.Height);
            var actionTop = Math.Max(230, contentHeight - 52);
            var descriptionTop = 390;
            _detailTitle.MaximumSize = new Size(contentWidth, 0);
            _detailMetricsPanel.Width = contentWidth;
            _detailTrendPanel.Width = contentWidth;
            _detailMeta.MaximumSize = new Size(contentWidth, 0);
            _detailDescription.Width = contentWidth;
            _detailDescription.Location = new Point(14, descriptionTop);
            _detailDescription.Height = Math.Max(64, actionTop - descriptionTop - 10);
            _detailActionButton.Location = new Point(14, actionTop);
            _detailActionButton.Anchor = AnchorStyles.Left | AnchorStyles.Bottom;
        };

        var contentSplit = new SplitContainer
        {
            Dock = DockStyle.Fill,
            FixedPanel = FixedPanel.Panel2,
            BackColor = _bgColor,
            SplitterWidth = 6,
            Panel2Collapsed = true
        };
        _ticketListView.Visible = false;
        contentSplit.Panel1.Controls.Add(_ticketListView);
        contentSplit.Panel1.Controls.Add(_ticketCardsPanel);
        contentSplit.Panel2.Controls.Add(_detailPanel);

        rootPanel.Controls.Add(_headerPanel, 0, 0);
        rootPanel.Controls.Add(toolbarPanel, 0, 1);
        rootPanel.Controls.Add(contentSplit, 0, 2);

        _dashboardWebView = new WebView2
        {
            Dock = DockStyle.Fill,
            BackColor = _bgColor
        };
        rootPanel.Visible = false;
        Controls.Add(rootPanel);
        Controls.Add(_dashboardWebView);
        _dashboardWebView.BringToFront();
        _menuPanel.Location = new Point(ClientSize.Width - _menuPanel.Width - 16, 96);
        _menuPanel.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        Controls.Add(_menuPanel);
        _menuPanel.BringToFront();
        _notificationPanel = new Panel
        {
            Width = 300,
            Height = 320,
            BackColor = Color.White,
            BorderStyle = BorderStyle.FixedSingle,
            Anchor = AnchorStyles.Top | AnchorStyles.Right,
            Location = new Point(ClientSize.Width - 316, 96),
            Visible = false,
            Padding = new Padding(12),
            TabStop = true
        };
        ApplyRoundedSurface(_notificationPanel, 12, Color.FromArgb(220, 209, 209, 214));
        Controls.Add(_notificationPanel);
        _notificationPanel.BringToFront();
        _menuToggleButton.Click += (_, _) =>
        {
            _menuPanel.Visible = !_menuPanel.Visible;
            _notificationPanel.Visible = false;
            _menuPanel.BringToFront();
            _menuToggleButton.Focus();
        };
        Resize += (_, _) =>
        {
            _menuPanel.Location = new Point(ClientSize.Width - _menuPanel.Width - 16, 96);
            _notificationPanel.Location = new Point(ClientSize.Width - _notificationPanel.Width - 16, 96);
        };
        RefreshNotificationPanel();

        _ticketModalOverlay = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.Transparent,
            Visible = false,
            TabStop = true
        };
        _ticketModalOverlay.Paint += (_, eventArgs) =>
        {
            using var overlayBrush = new SolidBrush(Color.FromArgb(84, 0, 0, 0));
            eventArgs.Graphics.FillRectangle(overlayBrush, _ticketModalOverlay.ClientRectangle);
        };
        _ticketModalOverlay.KeyDown += (_, eventArgs) =>
        {
            if (eventArgs.KeyCode == Keys.Escape)
            {
                CloseTicketModal();
            }
        };
        Controls.Add(_ticketModalOverlay);

        Action configureContentSplit = () =>
        {
            if (contentSplit.Width <= 0)
            {
                return;
            }

            const int panel1Minimum = 0;
            const int panel2Minimum = 0;
            var availableWidth = contentSplit.Width - contentSplit.SplitterWidth;
            if (availableWidth < panel1Minimum + panel2Minimum)
            {
                return;
            }

            var desiredDistance = (int)(availableWidth * 0.68);
            var maximumDistance = availableWidth - panel2Minimum;

            try
            {
                contentSplit.SplitterDistance = Math.Clamp(desiredDistance, panel1Minimum, maximumDistance);
                contentSplit.Panel1MinSize = panel1Minimum;
                contentSplit.Panel2MinSize = panel2Minimum;
                contentSplit.SplitterDistance = Math.Clamp(desiredDistance, contentSplit.Panel1MinSize, contentSplit.Width - contentSplit.Panel2MinSize);
            }
            catch (InvalidOperationException)
            {
                // O layout pode ser recalculado novamente durante a primeira medição do formulário.
            }
        };
        contentSplit.Resize += (_, _) => configureContentSplit();
        Shown += (_, _) => BeginInvoke(configureContentSplit);
        Shown += async (_, _) => await InitializeDashboardAsync();

        _notifyIcon = new NotifyIcon(components ?? new Container())
        {
            Text = AppReleaseInfo.DisplayName,
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath) ?? SystemIcons.Application,
            BalloonTipTitle = "Chamados"
        };
        _notifyIcon.ContextMenuStrip = BuildContextMenu();
        _notifyIcon.Click += (_, _) => ShowMainWindow();

        _pollTimer = new Timer { Interval = 30_000 };
        _pollTimer.Tick += async (_, _) => await PollAndNotifyAsync();

        // Only start background timers and perform network/database polling at runtime.
        if (!isDesignTime)
        {
            _notifyIcon.Visible = true;
            _pollTimer.Start();
            ApplyTheme(_darkTheme);
            UpdateSelectedTicketDetails();
            _ = PollAndNotifyAsync();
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
            await _dashboardWebView.EnsureCoreWebView2Async();

            var core = _dashboardWebView.CoreWebView2;
            core.Settings.AreDefaultContextMenusEnabled = false;
            core.Settings.AreDevToolsEnabled = false;
            core.Settings.IsStatusBarEnabled = false;
            core.Settings.IsZoomControlEnabled = false;
            core.WebMessageReceived += HandleDashboardMessage;
            core.NavigationCompleted += (_, eventArgs) =>
            {
                if (!eventArgs.IsSuccess)
                {
                    MessageBox.Show(
                        this,
                        $"Falha ao carregar o dashboard ({eventArgs.WebErrorStatus}).",
                        AppReleaseInfo.DisplayName,
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Error);
                }
            };
            _dashboardWebView.NavigateToString(LoadDashboardHtml());
        }
        catch (WebView2RuntimeNotFoundException ex)
        {
            MessageBox.Show(
                this,
                $"O runtime do WebView2 não está instalado.\n\n{ex.Message}",
                AppReleaseInfo.DisplayName,
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
        catch (COMException ex)
        {
            MessageBox.Show(
                this,
                $"Não foi possível inicializar o WebView2.\n\n{ex.Message}",
                AppReleaseInfo.DisplayName,
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
        catch (InvalidOperationException ex)
        {
            MessageBox.Show(
                this,
                $"Não foi possível carregar o dashboard.\n\n{ex.Message}",
                AppReleaseInfo.DisplayName,
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
    }

    private static string LoadDashboardHtml()
    {
        using var stream = Assembly.GetExecutingAssembly()
            .GetManifestResourceStream("TicketAlert.Dashboard.html")
            ?? throw new InvalidOperationException("O recurso HTML do dashboard não foi encontrado.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    private void HandleDashboardMessage(object? sender, CoreWebView2WebMessageReceivedEventArgs eventArgs)
    {
        try
        {
            using var document = JsonDocument.Parse(eventArgs.WebMessageAsJson);
            var root = document.RootElement;
            if (!root.TryGetProperty("type", out var typeNode) || typeNode.ValueKind != JsonValueKind.String)
            {
                Console.WriteLine("[ticket-alert] Dashboard sent a message without a valid type.");
                return;
            }

            switch (typeNode.GetString())
            {
                case "ready":
                    _dashboardReady = true;
                    UpdateDashboard();
                    break;
                case "refresh":
                    _ = PollAndNotifyAsync();
                    break;
                case "markAllRead":
                    _notifications.Clear();
                    _unreadCommentIds.Clear();
                    _notificationButton.Text = "Sino 0";
                    RefreshNotificationPanel();
                    UpdateDashboard();
                    break;
                case "markRead":
                    if (TryGetDashboardTicketKey(root, out var readTicketKey))
                    {
                        _notifications.RemoveAll(notification => notification.TicketId == readTicketKey);
                        foreach (var comment in _currentComments.Where(comment => comment.TicketId == readTicketKey))
                        {
                            _unreadCommentIds.Remove(comment.Id);
                        }

                        _notificationButton.Text = $"Sino {_notifications.Count}";
                        RefreshNotificationPanel();
                        UpdateDashboard();
                    }
                    break;
                case "openTicket":
                    if (TryGetDashboardTicketKey(root, out var ticketId))
                    {
                        var ticket = _currentDisplayedTickets.FirstOrDefault(item => item.Id == ticketId);
                        if (ticket is null)
                        {
                            Console.WriteLine($"[ticket-alert] Dashboard requested unavailable ticket {ticketId}.");
                            break;
                        }

                        var detailForm = new TicketDetailForm(ticket, _userProfile);
                        BeginInvoke(new Action(() =>
                        {
                            using (detailForm)
                            {
                                detailForm.ShowDialog(this);
                            }
                        }));
                    }
                    break;
                default:
                    Console.WriteLine($"[ticket-alert] Dashboard sent unsupported message '{typeNode.GetString()}'.");
                    break;
            }
        }
        catch (JsonException ex)
        {
            Console.WriteLine($"[ticket-alert] Dashboard sent invalid JSON: {ex.Message}");
        }
    }

    private static bool TryGetDashboardTicketKey(JsonElement root, out int ticketId)
    {
        if (root.TryGetProperty("ticketKey", out var ticketIdNode) && ticketIdNode.TryGetInt32(out ticketId))
        {
            return true;
        }

        ticketId = 0;
        Console.WriteLine("[ticket-alert] Dashboard message contained an invalid ticket id.");
        return false;
    }

    private void UpdateDashboard(string? error = null)
    {
        if (!_dashboardReady || IsDisposed || _dashboardWebView.CoreWebView2 is not { } core)
        {
            return;
        }

        var events = _currentDisplayedTickets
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
            .Select(item => new
            {
                id = item.Id,
                ticketKey = item.TicketKey,
                ticketId = item.TicketId,
                type = item.Type,
                title = item.Title,
                from = item.From,
                to = item.To,
                age = item.Age,
                unread = item.Unread,
                detail = item.Detail,
                author = item.Author,
                preview = item.Preview
            });

        var payload = new
        {
            type = "tickets",
            events,
            lastSync = DateTime.Now.ToString("HH:mm"),
            connected = !_databaseUnavailable,
            error
        };

        core.PostWebMessageAsJson(JsonSerializer.Serialize(payload));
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

    private static string FormatDashboardAge(DateTime openedAt)
    {
        if (openedAt == DateTime.MinValue)
        {
            return "data não informada";
        }

        var age = DateTime.Now - openedAt;
        if (age.TotalMinutes < 1)
        {
            return "agora";
        }

        if (age.TotalHours < 1)
        {
            return $"há {Math.Max(1, (int)age.TotalMinutes)} min";
        }

        if (age.TotalDays < 1)
        {
            return $"há {Math.Max(1, (int)age.TotalHours)} h";
        }

        return $"há {(int)age.TotalDays} d";
    }

    private Task<UserProfile?> AuthenticateCurrentUserAsync()
    {
        if (_userProfile is null)
        {
            _statusLabel.Text = "Sessão de usuário não autenticada.";
            return Task.FromResult<UserProfile?>(null);
        }

        return Task.FromResult<UserProfile?>(_userProfile);
    }

    private ContextMenuStrip BuildContextMenu()
    {
        var menu = new ContextMenuStrip();
        menu.Items.Add("Verificar agora", null, async (_, _) => await PollAndNotifyAsync());
        menu.Items.Add("Configurações", null, async (_, _) => await OpenSettingsMenuAsync());
        menu.Items.Add("Abrir", null, (_, _) => ShowMainWindow());
        menu.Items.Add("Fechar", null, (_, _) => ExitApplication());
        return menu;
    }

    private void HandleFormClosing(object? sender, FormClosingEventArgs e)
    {
        if (_allowApplicationExit)
        {
            return;
        }

        e.Cancel = true;
        HideToTray();
    }

    private void HideToTray()
    {
        ShowInTaskbar = false;
        Hide();
    }

    private void ShowMainWindow()
    {
        if (WindowState == FormWindowState.Minimized)
        {
            WindowState = FormWindowState.Normal;
        }

        PositionWindowBottomRight();

        Opacity = 1;
        ShowInTaskbar = true;
        Visible = true;
        BringToFront();
        Activate();
    }

    private void PositionWindowBottomRight()
    {
        var workingArea = Screen.PrimaryScreen?.WorkingArea ?? SystemInformation.WorkingArea;
        Location = new Point(
            Math.Max(workingArea.Left, workingArea.Right - Width),
            Math.Max(workingArea.Top, workingArea.Bottom - Height));
    }

    private void ExitApplication()
    {
        _allowApplicationExit = true;
        _pollTimer.Stop();
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
        Application.Exit();
    }

    private void Logout()
    {
        LogoutRequested = true;
        _allowApplicationExit = true;
        _pollTimer.Stop();
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
        Close();
    }

    private async Task OpenSettingsMenuAsync()
    {
        var currentVersion = AppReleaseInfo.CurrentVersion;
        var checker = new AppUpdateChecker(
            AppReleaseInfo.ManifestUrl(_configuration),
            currentVersion,
            new HttpClient { Timeout = TimeSpan.FromSeconds(5) });

        var result = await checker.CheckAsync();

        var message = result.HasUpdate
            ? $"Nova versão disponível: {result.LatestVersion}\n\n{result.ReleaseNotes}"
            : result.Message;

        var dialog = new Form
        {
            Text = "Configurações",
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MinimizeBox = false,
            MaximizeBox = false,
            ShowInTaskbar = false,
            ClientSize = new Size(420, 300),
            BackColor = _darkTheme ? Color.FromArgb(20, 24, 33) : Color.FromArgb(245, 245, 247)
        };

        var title = new Label
        {
            Text = "Configurações",
            AutoSize = true,
            Font = UiFont(13F, FontStyle.Bold),
            ForeColor = _darkTheme ? Color.White : Color.FromArgb(28, 28, 30),
            Location = new Point(18, 18)
        };

        var versionLabel = new Label
        {
            Text = $"Versão atual: {currentVersion}",
            AutoSize = true,
            Font = UiFont(10F),
            ForeColor = _darkTheme ? Color.FromArgb(200, 220, 255) : Color.FromArgb(40, 40, 45),
            Location = new Point(18, 52)
        };

        var startupCheckBox = new CheckBox
        {
            Text = "Iniciar automaticamente com o Windows",
            AutoSize = true,
            Checked = AppStartupManager.IsEnabled(),
            Font = UiFont(9F),
            ForeColor = _darkTheme ? Color.White : Color.FromArgb(28, 28, 30),
            Location = new Point(18, 76),
            Cursor = Cursors.Hand
        };
        var revertingStartupCheckBox = false;
        startupCheckBox.CheckedChanged += (_, _) =>
        {
            if (revertingStartupCheckBox)
            {
                return;
            }

            try
            {
                AppStartupManager.SetEnabled(startupCheckBox.Checked);
            }
            catch (Exception exception)
            {
                revertingStartupCheckBox = true;
                startupCheckBox.Checked = !startupCheckBox.Checked;
                revertingStartupCheckBox = false;
                MessageBox.Show(
                    dialog,
                    $"Não foi possível alterar a inicialização automática.\n\n{exception.Message}",
                    AppReleaseInfo.DisplayName,
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
            }
        };

        var messageBox = new TextBox
        {
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            BorderStyle = BorderStyle.None,
            BackColor = _darkTheme ? Color.FromArgb(30, 35, 46) : Color.White,
            ForeColor = _darkTheme ? Color.White : Color.FromArgb(30, 30, 30),
            Font = UiFont(9F),
            Location = new Point(18, 112),
            Width = 380,
            Height = 90,
            Text = message
        };
        ApplyRoundedSurface(messageBox, 10, _darkTheme ? Color.FromArgb(70, 84, 109) : Color.FromArgb(220, 220, 220));

        var checkButton = new Button
        {
            Text = "Buscar atualizações",
            Width = 160,
            Height = 34,
            Location = new Point(18, 238),
            FlatStyle = FlatStyle.Flat,
            BackColor = _primaryColor,
            ForeColor = Color.White,
            Font = UiFont(9F, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        checkButton.FlatAppearance.BorderSize = 0;
        ApplyRoundedSurface(checkButton, 10, Color.FromArgb(0, 122, 255));

        var installButton = new Button
        {
            Text = "Baixar e instalar",
            Width = 120,
            Height = 34,
            Location = new Point(180, 238),
            FlatStyle = FlatStyle.Flat,
            BackColor = _successColor,
            ForeColor = Color.White,
            Font = UiFont(9F, FontStyle.Bold),
            Cursor = Cursors.Hand,
            Enabled = result.HasUpdate
        };
        installButton.FlatAppearance.BorderSize = 0;
        ApplyRoundedSurface(installButton, 10, Color.FromArgb(52, 199, 89));

        void UpdateUpdateControls(UpdateCheckResult updateResult)
        {
            messageBox.Text = updateResult.HasUpdate
                ? $"Nova versão disponível: {updateResult.LatestVersion}\n\n{updateResult.ReleaseNotes}"
                : updateResult.Message;
            installButton.Enabled = updateResult.HasUpdate;
        }

        checkButton.Click += async (_, _) =>
        {
            var updatedResult = await checker.CheckAsync();
            UpdateUpdateControls(updatedResult);
        };
        installButton.Click += async (_, _) =>
        {
            installButton.Enabled = false;
            checkButton.Enabled = false;
            messageBox.Text = "Baixando o instalador...";

            try
            {
                var update = await checker.CheckAsync();
                if (!update.HasUpdate)
                {
                    UpdateUpdateControls(update);
                    return;
                }

                var installerPath = await checker.DownloadInstallerAsync(update);
                AppUpdateChecker.LaunchInstaller(installerPath);
                dialog.Close();
                ExitApplication();
            }
            catch (Exception exception)
            {
                messageBox.Text = $"Não foi possível instalar a atualização.\n\n{exception.Message}";
                checkButton.Enabled = true;
            }
        };

        var closeButton = new Button
        {
            Text = "Fechar",
            Width = 90,
            Height = 34,
            Location = new Point(312, 238),
            FlatStyle = FlatStyle.Flat,
            BackColor = _darkTheme ? Color.FromArgb(58, 58, 60) : Color.FromArgb(235, 235, 240),
            ForeColor = _darkTheme ? Color.White : Color.FromArgb(28, 28, 30),
            Font = UiFont(9F),
            Cursor = Cursors.Hand
        };
        closeButton.FlatAppearance.BorderSize = 0;
        ApplyRoundedSurface(closeButton, 10, _darkTheme ? Color.FromArgb(72, 72, 74) : Color.FromArgb(220, 220, 220));
        closeButton.Click += (_, _) => dialog.Close();

        dialog.Controls.Add(title);
        dialog.Controls.Add(versionLabel);
        dialog.Controls.Add(startupCheckBox);
        dialog.Controls.Add(messageBox);
        dialog.Controls.Add(checkButton);
        dialog.Controls.Add(installButton);
        dialog.Controls.Add(closeButton);
        dialog.ShowDialog(this);
    }

    public static List<TicketItem> FilterOpenTickets(IEnumerable<TicketItem> tickets)
    {
        return tickets
            .Where(ticket => ticket.Status == TicketStatus.Open || ticket.Status == TicketStatus.Pending)
            .OrderBy(ticket => ticket.Id)
            .ToList();
    }

    private void ConfigureTicketColumns()
    {
        if (_ticketListView.Columns.Count < 7 || _ticketListView.ClientSize.Width <= 0)
        {
            return;
        }

        var width = Math.Max(480, _ticketListView.ClientSize.Width - SystemInformation.VerticalScrollBarWidth - 8);
        _ticketListView.Columns[0].Width = Math.Max(52, (int)(width * 0.07));
        _ticketListView.Columns[1].Width = Math.Max(160, (int)(width * 0.38));
        _ticketListView.Columns[2].Width = Math.Max(92, (int)(width * 0.13));
        _ticketListView.Columns[3].Width = Math.Max(92, (int)(width * 0.13));
        _ticketListView.Columns[4].Width = Math.Max(92, (int)(width * 0.12));
        _ticketListView.Columns[5].Width = Math.Max(105, (int)(width * 0.12));
        _ticketListView.Columns[6].Width = Math.Max(58, width - Enumerable.Range(0, 6).Sum(index => _ticketListView.Columns[index].Width));
    }

    private async Task LoadUserDisplayNamesAsync(IEnumerable<int> userIds)
    {
        var ids = userIds
            .Where(id => id > 0)
            .Distinct()
            .Except(_userDisplayNames.Keys)
            .ToList();

        if (ids.Count == 0)
        {
            return;
        }

        foreach (var id in ids)
        {
            try
            {
                var name = await ResolveUserDisplayNameAsync(id);
                if (!string.IsNullOrWhiteSpace(name))
                {
                    _userDisplayNames[id] = name;
                }
            }
            catch (Exception exception)
            {
                Console.WriteLine($"[ticket-alert] Failed to resolve display name for user {id}: {exception.Message}");
            }
        }
    }

    private async Task<string> ResolveUserDisplayNameAsync(int userId)
    {
        if (userId <= 0)
        {
            return string.Empty;
        }

        if (_userDisplayNames.TryGetValue(userId, out var knownName) && !string.IsNullOrWhiteSpace(knownName))
        {
            return knownName;
        }

        await using var connection = new MySqlConnector.MySqlConnection(_connectionString);
        await connection.OpenAsync();

        const string sql = @"
            SELECT nome
            FROM usuarios
            WHERE id = @userId
            LIMIT 1;";

        await using var command = new MySqlConnector.MySqlCommand(sql, connection);
        command.Parameters.AddWithValue("@userId", userId);

        await using var reader = await command.ExecuteReaderAsync();
        if (!await reader.ReadAsync())
        {
            return string.Empty;
        }

        var displayName = reader.IsDBNull(reader.GetOrdinal("nome"))
            ? null
            : reader.GetString("nome");

        return string.IsNullOrWhiteSpace(displayName) ? string.Empty : displayName.Trim();
    }

    public static string FormatUserLabel(int userId, IReadOnlyDictionary<int, string>? displayNames = null)
    {
        if (userId <= 0)
        {
            return "Não informado";
        }

        if (displayNames is not null && displayNames.TryGetValue(userId, out var displayName) && !string.IsNullOrWhiteSpace(displayName))
        {
            return displayName.Trim();
        }

        return $"ID {userId}";
    }

    private void RefreshTicketList(IEnumerable<TicketItem> tickets)
    {
        _currentDisplayedTickets = tickets
            .OrderBy(ticket => ticket.Id)
            .ToList();

        _ = LoadUserDisplayNamesAsync(_currentDisplayedTickets
            .SelectMany(ticket => new[] { ticket.OperatorId, ticket.OpenedById, ticket.ResponsibleId }));
        RefreshTicketListFromCurrentCollection();

        var statusScope = _userProfile?.Role == UserRole.Admin
            ? "todos os usuários"
            : $"usuário {_userProfile?.Username ?? "não autenticado"}";
        _statusLabel.Text = $"Monitoramento ativo · {statusScope}";
        _lastUpdateLabel.Text = "Atualizado " + DateTime.Now.ToString("HH:mm:ss");
        UpdateDashboard();
    }

    private void RefreshTicketListFromCurrentCollection()
    {
        var query = _searchBox.Text.Trim();
        var selectedPriority = _selectedPriorityFilter;

        var filtered = _currentDisplayedTickets
            .Where(ticket =>
            {
                var userName = _userProfile?.Username ?? string.Empty;
                var matchesText = string.IsNullOrWhiteSpace(query)
                    || ticket.Id.ToString().Contains(query, StringComparison.OrdinalIgnoreCase)
                    || ticket.Title.Contains(query, StringComparison.OrdinalIgnoreCase)
                    || userName.Contains(query, StringComparison.OrdinalIgnoreCase);

                var priorityLabel = GetPriorityText(ticket.Priority);
                var matchesPriority = selectedPriority == "Todas" || string.Equals(priorityLabel, selectedPriority, StringComparison.OrdinalIgnoreCase);

                return matchesText && matchesPriority;
            })
            .ToList();

        _ticketListView.BeginUpdate();
        _ticketListView.Items.Clear();

        foreach (var ticket in filtered)
        {
            var line = new ListViewItem(new[]
            {
                ticket.Id.ToString(),
                ticket.Title,
                GetPriorityText(ticket.Priority),
                GetStatusText(ticket.Status),
                FormatUserLabel(ticket.ResponsibleId, _userDisplayNames),
                ticket.OpenedAt == DateTime.MinValue ? "Não informado" : ticket.OpenedAt.ToString("dd/MM HH:mm"),
                "Ver"
            });
            line.UseItemStyleForSubItems = false;
            line.BackColor = _darkTheme
                ? ( _ticketListView.Items.Count % 2 == 0 ? Color.FromArgb(15, 27, 47) : Color.FromArgb(18, 32, 54))
                : (_ticketListView.Items.Count % 2 == 0 ? Color.White : Color.FromArgb(248, 250, 252));
            line.ForeColor = _darkTheme ? Color.FromArgb(226, 232, 240) : Color.FromArgb(31, 41, 55);
            line.Font = new Font("Segoe UI", 9.5F, FontStyle.Regular);

            var priorityColor = GetPriorityColor(ticket.Priority);
            line.SubItems[2].BackColor = priorityColor;
            line.SubItems[2].ForeColor = Color.White;
            line.SubItems[2].Font = new Font("Segoe UI", 9F, FontStyle.Bold);

            var statusColor = GetStatusColor(ticket.Status);
            line.SubItems[3].BackColor = statusColor;
            line.SubItems[3].ForeColor = Color.White;
            line.SubItems[3].Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            line.SubItems[6].ForeColor = _primaryColor;
            line.SubItems[6].Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            _ticketListView.Items.Add(line);
        }

        _ticketListView.EndUpdate();
        StyleTicketListItems();
        RefreshTicketCards(filtered);
        UpdateSelectedTicketDetails();
    }

    private void RefreshTicketCards(IEnumerable<TicketItem> tickets)
    {
        _ticketCardsPanel.SuspendLayout();
        _ticketCardsPanel.Controls.Clear();

        foreach (var ticket in tickets)
        {
            var card = CreateTicketCard(ticket);
            _ticketCardsPanel.Controls.Add(card);
        }

        _ticketCardsPanel.ResumeLayout(true);
        ResizeTicketCards();
        _ticketCardsPanel.AutoScrollPosition = Point.Empty;
    }

    private void ResizeTicketCards()
    {
        if (_ticketCardsPanel.ClientSize.Width <= 0)
        {
            return;
        }

        var cardWidth = Math.Max(
            280,
            _ticketCardsPanel.ClientSize.Width
            - _ticketCardsPanel.Padding.Horizontal
            - SystemInformation.VerticalScrollBarWidth
            - 4);
        foreach (Control card in _ticketCardsPanel.Controls)
        {
            card.Width = cardWidth;
            var labels = card.Controls.OfType<Label>().ToDictionary(label => label.Name);
            if (labels.TryGetValue("TicketTitle", out var title))
            {
                title.SetBounds(12, 25, Math.Max(140, cardWidth - 58), 24);
            }

            if (labels.TryGetValue("TicketAge", out var age))
            {
                age.SetBounds(Math.Max(12, cardWidth - 150), 7, 132, 18);
            }

            if (labels.TryGetValue("StatusBadge", out var statusBadge))
            {
                statusBadge.Location = new Point(12, 53);
            }

            if (labels.TryGetValue("PriorityBadge", out var priorityBadge))
            {
                priorityBadge.Location = new Point(
                    labels.TryGetValue("StatusBadge", out statusBadge) ? statusBadge.Right + 7 : 80,
                    53);
            }

            if (labels.TryGetValue("TicketMeta", out var meta))
            {
                meta.SetBounds(12, 80, Math.Max(140, cardWidth - 48), 18);
            }

            if (labels.TryGetValue("TicketChevron", out var chevron))
            {
                chevron.SetBounds(cardWidth - 30, 37, 20, 26);
            }
        }
    }

    private Panel CreateTicketCard(TicketItem ticket)
    {
        var cardBackground = _darkTheme ? Color.FromArgb(44, 44, 46) : Color.White;
        var card = new BufferedPanel
        {
            Height = 100,
            Margin = new Padding(0, 0, 0, 6),
            BackColor = cardBackground,
            BorderStyle = BorderStyle.None,
            Cursor = Cursors.Hand,
            Tag = ticket.Id
        };
        ApplyRoundedSurface(card, 14, Color.FromArgb(229, 229, 234));

        var idLabel = new Label
        {
            Name = "TicketId",
            Text = $"#{ticket.Id}",
            AutoSize = true,
            Font = new Font(UiFontFamily, 8F, FontStyle.Bold),
            ForeColor = _mutedColor,
            Location = new Point(12, 7)
        };

        var ageLabel = new Label
        {
            Name = "TicketAge",
            Text = ticket.OpenedAt == DateTime.MinValue ? "data não informada" : ticket.OpenedAt.ToString("dd/MM HH:mm"),
            AutoEllipsis = true,
            AutoSize = false,
            Font = UiFont(8F),
            ForeColor = _mutedColor,
            TextAlign = ContentAlignment.MiddleRight,
            Location = new Point(0, 7),
            Size = new Size(132, 18)
        };

        var titleLabel = new Label
        {
            Name = "TicketTitle",
            Text = ticket.Title,
            AutoEllipsis = true,
            AutoSize = false,
            Font = UiFont(9.5F, FontStyle.Bold),
            ForeColor = _textColor,
            Location = new Point(12, 25),
            Height = 24
        };

        var statusBadge = CreateTicketBadge(
            "StatusBadge",
            GetStatusText(ticket.Status),
            GetStatusColor(ticket.Status));
        statusBadge.Location = new Point(12, 53);

        var priorityBadge = CreateTicketBadge(
            "PriorityBadge",
            GetPriorityText(ticket.Priority),
            GetPriorityColor(ticket.Priority));
        priorityBadge.Location = new Point(statusBadge.Right + 7, 53);

        var metaLabel = new Label
        {
            Name = "TicketMeta",
            Text = $"Responsável: {FormatUserLabel(ticket.ResponsibleId, _userDisplayNames)}",
            AutoEllipsis = true,
            AutoSize = false,
            Font = UiFont(8F),
            ForeColor = _mutedColor,
            Location = new Point(12, 80),
            Height = 18
        };

        var chevronLabel = new Label
        {
            Name = "TicketChevron",
            Text = "›",
            AutoSize = false,
            Font = UiFont(18F),
            ForeColor = _mutedColor,
            TextAlign = ContentAlignment.MiddleCenter,
            Location = new Point(0, 37),
            Size = new Size(20, 26)
        };

        card.Controls.Add(idLabel);
        card.Controls.Add(ageLabel);
        card.Controls.Add(titleLabel);
        card.Controls.Add(statusBadge);
        card.Controls.Add(priorityBadge);
        card.Controls.Add(metaLabel);
        card.Controls.Add(chevronLabel);
        card.AccessibleDescription = $"{ticket.Title}. {GetStatusText(ticket.Status)}. {GetPriorityText(ticket.Priority)}.";
        AddCardClickHandler(card, ticket.Id);
        return card;
    }

    private Label CreateTicketBadge(string name, string text, Color accent)
    {
        var background = _darkTheme ? Color.FromArgb(44, 44, 46) : Color.White;
        var badge = new Label
        {
            Name = name,
            Text = text,
            AutoSize = true,
            Padding = new Padding(8, 3, 8, 3),
            BackColor = BlendColor(accent, background, _darkTheme ? 0.22 : 0.12),
            ForeColor = _darkTheme
                ? BlendColor(accent, Color.White, 0.28)
                : BlendColor(accent, Color.FromArgb(28, 28, 30), 0.18),
            Font = UiFont(8F, FontStyle.Bold),
            BorderStyle = BorderStyle.None,
            Margin = new Padding(0),
            Tag = accent
        };
        ApplyRoundedSurface(badge, 10, Color.FromArgb(0, 0, 0, 0));
        return badge;
    }

    private static string FormatOpenedAt(DateTime openedAt)
    {
        return openedAt == DateTime.MinValue ? "data não informada" : $"aberto em {openedAt:dd/MM HH:mm}";
    }

    private void AddCardClickHandler(Control control, int ticketId)
    {
        control.Click += (_, _) =>
        {
            var ticket = _currentDisplayedTickets.FirstOrDefault(item => item.Id == ticketId);
            if (ticket is null)
            {
                return;
            }

            SelectTicket(ticketId);
            ShowTicketModal(ticket);
        };
        foreach (Control child in control.Controls)
        {
            AddCardClickHandler(child, ticketId);
        }
    }

    private void SelectTicket(int ticketId)
    {
        foreach (ListViewItem item in _ticketListView.Items)
        {
            item.Selected = string.Equals(item.SubItems[0].Text, ticketId.ToString(), StringComparison.Ordinal);
        }

        UpdateSelectedTicketDetails();
    }

    private void StyleTicketListItems()
    {
        var baseColor = _darkTheme ? Color.FromArgb(15, 27, 47) : Color.White;
        var alternateColor = _darkTheme ? Color.FromArgb(18, 32, 54) : Color.FromArgb(248, 250, 252);
        var textColor = _darkTheme ? Color.FromArgb(226, 232, 240) : Color.FromArgb(31, 41, 55);

        for (var index = 0; index < _ticketListView.Items.Count; index++)
        {
            var item = _ticketListView.Items[index];
            item.UseItemStyleForSubItems = false;
            item.BackColor = index % 2 == 0 ? baseColor : alternateColor;
            item.ForeColor = textColor;
            item.Font = new Font("Segoe UI", 9.5F, FontStyle.Regular);

            if (item.SubItems.Count <= 6)
            {
                continue;
            }

            item.SubItems[2].BackColor = GetPriorityColor(TicketPriorityHelper.GetPriorityLevel(item.SubItems[2].Text));
            item.SubItems[2].ForeColor = Color.White;
            item.SubItems[2].Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            item.SubItems[3].BackColor = GetStatusColor(GetTicketStatusFromText(item.SubItems[3].Text));
            item.SubItems[3].ForeColor = Color.White;
            item.SubItems[3].Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            item.SubItems[6].ForeColor = _primaryColor;
            item.SubItems[6].Font = new Font("Segoe UI", 9F, FontStyle.Bold);
        }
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

    private static Panel CreateMetricTile(string title, string value, Color accent)
    {
        var tile = new Panel
        {
            Width = 74,
            Height = 82,
            BackColor = Color.FromArgb(15, 23, 42),
            BorderStyle = BorderStyle.None,
            Padding = new Padding(6)
        };
        ApplyRoundedSurface(tile, 10, Color.FromArgb(220, 209, 209, 214));

        var labelTitle = new Label
        {
            Text = title,
            AutoSize = true,
            Font = UiFont(7.5F),
            ForeColor = Color.FromArgb(148, 163, 184),
            Location = new Point(6, 8)
        };

        var labelValue = new Label
        {
            Text = value,
            AutoSize = true,
            Font = UiFont(16F, FontStyle.Bold),
            ForeColor = accent,
            Location = new Point(6, 28)
        };

        var accentBar = new Panel
        {
            Width = 30,
            Height = 4,
            BackColor = accent,
            Location = new Point(6, 60),
            BorderStyle = BorderStyle.None
        };

        tile.Controls.Add(labelTitle);
        tile.Controls.Add(labelValue);
        tile.Controls.Add(accentBar);
        return tile;
    }

    private static Color GetPriorityColor(int priority)
    {
        return GetPriorityColor(TicketPriorityHelper.GetPriorityLevel(priority));
    }

    private static Color GetPriorityColor(TicketPriorityLevel priority)
    {
        return priority switch
        {
            TicketPriorityLevel.Critical => Color.FromArgb(239, 68, 68),
            TicketPriorityLevel.High => Color.FromArgb(249, 115, 22),
            TicketPriorityLevel.Normal => Color.FromArgb(59, 130, 246),
            _ => Color.FromArgb(16, 185, 129)
        };
    }

    private static Color GetStatusColor(TicketStatus status)
    {
        return status switch
        {
            TicketStatus.Open => Color.FromArgb(59, 130, 246),
            TicketStatus.Pending => Color.FromArgb(245, 158, 11),
            TicketStatus.Resolved => Color.FromArgb(16, 185, 129),
            TicketStatus.Closed => Color.FromArgb(107, 114, 128),
            _ => Color.FromArgb(100, 116, 139)
        };
    }

    private static string GetStatusText(TicketStatus status)
    {
        return status switch
        {
            TicketStatus.Open or TicketStatus.Pending => "Na fila",
            TicketStatus.Resolved => "Resolvido",
            TicketStatus.Closed => "Fechado",
            _ => "Desconhecido"
        };
    }

    private static Label CreateBadge(string text, Color fillColor, Color textColor)
    {
        var badge = new Label
        {
            Text = text,
            AutoSize = true,
            Padding = new Padding(8, 4, 8, 4),
            BackColor = fillColor,
            ForeColor = textColor,
            Font = UiFont(8.5F),
            BorderStyle = BorderStyle.None,
            Margin = new Padding(0)
        };
        ApplyRoundedSurface(badge, 9, Color.FromArgb(0, 0, 0, 0));
        return badge;
    }

    private static void SetButtonStyle(Button button, Color backColor, Color foreColor, Color hoverColor)
    {
        button.FlatStyle = FlatStyle.Flat;
        button.FlatAppearance.BorderSize = 0;
        button.BackColor = backColor;
        button.ForeColor = foreColor;
        button.Font = UiFont(10F);
        button.MouseEnter += (_, _) => button.BackColor = hoverColor;
        button.MouseLeave += (_, _) => button.BackColor = backColor;
        button.MouseDown += (_, _) => button.BackColor = Color.FromArgb(
            Math.Max(0, backColor.R - 24),
            Math.Max(0, backColor.G - 24),
            Math.Max(0, backColor.B - 24));
        button.MouseUp += (_, _) => button.BackColor = hoverColor;
    }

    private void DrawMiniTrendChart(Graphics graphics, IEnumerable<TicketItem> tickets)
    {
        var values = new[]
        {
            tickets.Count(ticket => ticket.Status == TicketStatus.Open),
            tickets.Count(ticket => ticket.Status == TicketStatus.Pending),
            tickets.Count(ticket => ticket.Status == TicketStatus.Resolved),
            tickets.Count(ticket => ticket.Status == TicketStatus.Closed),
            Math.Max(1, tickets.Count(ticket => TicketPriorityHelper.GetPriorityLevel(ticket.Priority) == TicketPriorityLevel.Critical))
        };

        var max = values.Max();
        if (max <= 0)
        {
            max = 1;
        }

        var width = _detailTrendPanel.Width - 20;
        var height = _detailTrendPanel.Height - 20;
        var xStep = width / (values.Length - 1);
        var pen = new Pen(Color.FromArgb(96, 165, 250), 2f);
        var brush = new SolidBrush(Color.FromArgb(59, 130, 246));

        var points = new List<PointF>();
        for (var i = 0; i < values.Length; i++)
        {
            var value = values[i];
            var barHeight = (float)(value / (double)max * (height - 10));
            var x = 10 + i * xStep;
            var barTop = height - barHeight + 10;
            var rect = new RectangleF(x - 8, barTop, 16, barHeight);
            graphics.FillRectangle(brush, rect);
            points.Add(new PointF(x, height + 10 - barHeight));
        }

        if (points.Count > 1)
        {
            graphics.DrawLines(pen, points.ToArray());
        }
    }

    private void OpenSelectedTicketDetails()
    {
        if (_ticketListView.SelectedItems.Count == 0)
        {
            return;
        }

        var selectedId = int.Parse(_ticketListView.SelectedItems[0].SubItems[0].Text);
        var ticket = _currentDisplayedTickets.FirstOrDefault(x => x.Id == selectedId);
        if (ticket is null)
        {
            return;
        }

        ShowTicketModal(ticket);
    }

    private void ShowTicketModal(TicketItem ticket)
    {
        _ticketModalOverlay.Controls.Clear();

        var modalCard = new Panel
        {
            Width = Math.Max(360, _ticketModalOverlay.ClientSize.Width - 24),
            Height = Math.Max(480, _ticketModalOverlay.ClientSize.Height - 24),
            BackColor = _darkTheme ? Color.FromArgb(44, 44, 46) : Color.White,
            Padding = new Padding(22),
            BorderStyle = BorderStyle.None,
            TabStop = true
        };
        ApplyRoundedSurface(modalCard, 18, _darkTheme
            ? Color.FromArgb(82, 82, 84)
            : Color.FromArgb(220, 209, 209, 214));

        var closeButton = new Button
        {
            Text = "×",
            Width = 34,
            Height = 34,
            Location = new Point(modalCard.Width - 56, 18),
            Anchor = AnchorStyles.Top | AnchorStyles.Right,
            FlatStyle = FlatStyle.Flat,
            BackColor = _darkTheme ? Color.FromArgb(58, 58, 60) : Color.FromArgb(242, 242, 247),
            ForeColor = _darkTheme ? Color.FromArgb(242, 242, 247) : Color.FromArgb(60, 60, 67),
            Font = UiFont(18F),
            Cursor = Cursors.Hand,
            TabStop = true
        };
        closeButton.FlatAppearance.BorderSize = 0;
        ApplyRoundedSurface(closeButton, 10, Color.FromArgb(0, 0, 0, 0));
        closeButton.Click += (_, _) => CloseTicketModal();

        var modalTitle = new Label
        {
            Text = "Detalhes do chamado",
            AutoSize = true,
            Font = UiFont(17F, FontStyle.Bold),
            ForeColor = _darkTheme ? Color.FromArgb(242, 242, 247) : Color.FromArgb(28, 28, 30),
            Location = new Point(22, 20)
        };

        var modalSubtitle = new Label
        {
            Text = $"Dados completos do chamado #{ticket.Id}",
            AutoSize = true,
            Font = UiFont(9F),
            ForeColor = _darkTheme ? Color.FromArgb(174, 174, 178) : Color.FromArgb(110, 110, 115),
            Location = new Point(24, 50)
        };

        var titleLabel = new Label
        {
            Text = ticket.Title,
            AutoEllipsis = true,
            AutoSize = false,
            Width = modalCard.Width - 52,
            Height = 48,
            Location = new Point(22, 82),
            Font = UiFont(12F, FontStyle.Bold),
            ForeColor = _darkTheme ? Color.FromArgb(242, 242, 247) : Color.FromArgb(28, 28, 30)
        };

        var statusBadge = CreateBadge(GetStatusText(ticket.Status), GetStatusColor(ticket.Status), Color.White);
        statusBadge.Location = new Point(22, 142);
        var priorityBadge = CreateBadge(GetPriorityText(ticket.Priority), GetPriorityColor(ticket.Priority), Color.White);
        priorityBadge.Location = new Point(112, 142);

        var detailsPanel = new TableLayoutPanel
        {
            Location = new Point(22, 190),
            Width = modalCard.Width - 44,
            Height = 208,
            ColumnCount = 2,
            RowCount = 5,
            BackColor = Color.Transparent,
            Margin = new Padding(0),
            Padding = new Padding(0)
        };
        detailsPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        detailsPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        for (var row = 0; row < detailsPanel.RowCount; row++)
        {
            detailsPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 20F));
        }

        detailsPanel.Controls.Add(CreateModalField("ID do chamado", ticket.Id.ToString()), 0, 0);
        detailsPanel.Controls.Add(CreateModalField("Operador", FormatUserLabel(ticket.OperatorId, _userDisplayNames)), 1, 0);
        detailsPanel.Controls.Add(CreateModalField("Responsável", FormatUserLabel(ticket.ResponsibleId, _userDisplayNames)), 0, 1);
        detailsPanel.Controls.Add(CreateModalField("Aberto por", FormatUserLabel(ticket.OpenedById, _userDisplayNames)), 1, 1);
        detailsPanel.Controls.Add(CreateModalField("Abertura", FormatTicketDate(ticket.OpenedAt)), 0, 2);
        detailsPanel.Controls.Add(CreateModalField("Encerramento", FormatTicketDate(ticket.ClosedAt)), 1, 2);
        detailsPanel.Controls.Add(CreateModalField("Prioridade", GetPriorityText(ticket.Priority)), 0, 3);
        detailsPanel.Controls.Add(CreateModalField("Status", GetStatusText(ticket.Status)), 1, 3);
        detailsPanel.Controls.Add(CreateModalField("Origem", "Banco de dados"), 0, 4);

        var descriptionHeader = new Label
        {
            Text = "Descrição",
            AutoSize = true,
            Font = UiFont(10F, FontStyle.Bold),
            ForeColor = _darkTheme ? Color.FromArgb(242, 242, 247) : Color.FromArgb(28, 28, 30),
            Location = new Point(22, 418)
        };

        var descriptionBox = new TextBox
        {
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            BorderStyle = BorderStyle.None,
            BackColor = _darkTheme ? Color.FromArgb(58, 58, 60) : Color.FromArgb(248, 248, 250),
            ForeColor = _darkTheme ? Color.FromArgb(242, 242, 247) : Color.FromArgb(28, 28, 30),
            Font = UiFont(10F),
            Location = new Point(22, 444),
            Width = modalCard.Width - 44,
            Height = modalCard.Height - 508,
            Text = string.IsNullOrWhiteSpace(ticket.Description) ? "Nenhuma descrição informada." : ticket.Description,
            Padding = new Padding(10)
        };
        ApplyRoundedSurface(descriptionBox, 12, _darkTheme
            ? Color.FromArgb(82, 82, 84)
            : Color.FromArgb(220, 209, 209, 214));

        modalCard.Controls.Add(modalTitle);
        modalCard.Controls.Add(modalSubtitle);
        modalCard.Controls.Add(closeButton);
        modalCard.Controls.Add(titleLabel);
        modalCard.Controls.Add(statusBadge);
        modalCard.Controls.Add(priorityBadge);
        modalCard.Controls.Add(detailsPanel);
        modalCard.Controls.Add(descriptionHeader);
        modalCard.Controls.Add(descriptionBox);
        _ticketModalOverlay.Controls.Add(modalCard);

        modalCard.Location = new Point(
            Math.Max(0, (_ticketModalOverlay.ClientSize.Width - modalCard.Width) / 2),
            Math.Max(0, (_ticketModalOverlay.ClientSize.Height - modalCard.Height) / 2));
        _ticketModalOverlay.Visible = true;
        _ticketModalOverlay.BringToFront();
        _ticketModalOverlay.Focus();
    }

    private Control CreateModalField(string labelText, string valueText)
    {
        var field = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.Transparent,
            Padding = new Padding(8, 5, 8, 5),
            Margin = new Padding(0, 0, 8, 8)
        };

        var label = new Label
        {
            Text = labelText,
            AutoSize = true,
            Font = UiFont(7.5F),
            ForeColor = _darkTheme ? Color.FromArgb(174, 174, 178) : Color.FromArgb(110, 110, 115),
            Location = new Point(8, 5)
        };
        var value = new Label
        {
            Text = valueText,
            AutoEllipsis = true,
            AutoSize = false,
            Width = 200,
            Height = 22,
            Font = UiFont(9F),
            ForeColor = _darkTheme ? Color.FromArgb(242, 242, 247) : Color.FromArgb(28, 28, 30),
            Location = new Point(8, 22),
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
        };

        field.Controls.Add(label);
        field.Controls.Add(value);
        ApplyRoundedSurface(field, 10, _darkTheme
            ? Color.FromArgb(82, 82, 84)
            : Color.FromArgb(232, 232, 237));
        return field;
    }

    private static string FormatTicketDate(DateTime date)
    {
        return date == DateTime.MinValue ? "Não informado" : date.ToString("dd/MM/yyyy HH:mm");
    }

    private static string FormatTicketDate(DateTime? date)
    {
        return date.HasValue ? FormatTicketDate(date.Value) : "Não informado";
    }

    private void CloseTicketModal()
    {
        _ticketModalOverlay.Visible = false;
        _ticketModalOverlay.Controls.Clear();
    }

    private void UpdateSelectedTicketDetails()
    {
        if (_ticketListView.SelectedItems.Count == 0)
        {
            _detailTitle.Text = "◎  Selecione um chamado para visualizar os detalhes";
            _detailTitle.ForeColor = _textColor;
            _detailStatusBadge.Text = "Aberto";
            _detailStatusBadge.BackColor = GetStatusColor(TicketStatus.Open);
            _detailPriorityBadge.Text = "Alta";
            _detailPriorityBadge.BackColor = GetPriorityColor(TicketPriorityLevel.High);
            _detailMeta.Text = "Selecione um item na lista";
            _detailDescription.Text = "Nenhum chamado selecionado.";
            _detailActionButton.Enabled = false;
            return;
        }

        var selectedId = int.Parse(_ticketListView.SelectedItems[0].SubItems[0].Text);
        var ticket = _currentDisplayedTickets.FirstOrDefault(x => x.Id == selectedId);
        if (ticket is null)
        {
            _detailActionButton.Enabled = false;
            return;
        }

        var statusText = GetStatusText(ticket.Status);
        var priorityText = GetPriorityText(ticket.Priority);
        _detailTitle.Text = $"#{ticket.Id} • {ticket.Title}";
        _detailStatusBadge.Text = statusText;
        _detailStatusBadge.BackColor = GetStatusColor(ticket.Status);
        _detailStatusBadge.ForeColor = Color.White;
        _detailPriorityBadge.Text = priorityText;
        _detailPriorityBadge.BackColor = GetPriorityColor(ticket.Priority);
        _detailPriorityBadge.ForeColor = Color.White;

        var openCount = _currentDisplayedTickets.Count(t => t.Status == TicketStatus.Open);
        var pendingCount = _currentDisplayedTickets.Count(t => t.Status == TicketStatus.Pending);
        var criticalCount = _currentDisplayedTickets.Count(t => TicketPriorityHelper.GetPriorityLevel(t.Priority) == TicketPriorityLevel.Critical);

        foreach (var metricTile in _detailMetricsPanel.Controls.OfType<Panel>())
        {
            var title = metricTile.Controls[0] as Label;
            var valueLabel = metricTile.Controls[1] as Label;
            if (title is null || valueLabel is null)
            {
                continue;
            }

            if (title.Text == "Abertos")
            {
                valueLabel.Text = openCount.ToString();
            }
            else if (title.Text == "Pendentes")
            {
                valueLabel.Text = pendingCount.ToString();
            }
            else if (title.Text == "Críticos")
            {
                valueLabel.Text = criticalCount.ToString();
            }
        }

        _detailMeta.Text = $"Operador: {FormatUserLabel(ticket.OperatorId, _userDisplayNames)} | Responsável: {FormatUserLabel(ticket.ResponsibleId, _userDisplayNames)}\nAberto em: {ticket.OpenedAt:dd/MM/yyyy HH:mm}";
        _detailDescription.Text = string.IsNullOrWhiteSpace(ticket.Description) ? ticket.Title : ticket.Description;
        _detailActionButton.Enabled = true;
        _detailTrendPanel.Invalidate();
    }

    private void ApplyTheme(bool darkMode)
    {
        var isDark = darkMode || _themeMode == UiThemeMode.Hyper;
        var isHyper = _themeMode == UiThemeMode.Hyper;
        _darkTheme = isDark;

        var background = isDark ? (isHyper ? Color.FromArgb(8, 10, 22) : Color.FromArgb(28, 28, 30)) : Color.FromArgb(242, 242, 247);
        var panel = isDark ? (isHyper ? Color.FromArgb(20, 26, 39) : Color.FromArgb(44, 44, 46)) : Color.White;
        var panelSoft = isDark ? (isHyper ? Color.FromArgb(30, 37, 55) : Color.FromArgb(58, 58, 60)) : Color.FromArgb(248, 248, 250);
        var muted = isDark ? (isHyper ? Color.FromArgb(148, 163, 184) : Color.FromArgb(174, 174, 178)) : Color.FromArgb(110, 110, 115);
        var text = isDark ? Color.FromArgb(242, 242, 247) : Color.FromArgb(28, 28, 30);
        var border = isDark ? (isHyper ? Color.FromArgb(59, 130, 246) : Color.FromArgb(72, 72, 74)) : Color.FromArgb(209, 209, 214);
        var input = isDark ? (isHyper ? Color.FromArgb(15, 23, 42) : Color.FromArgb(15, 23, 42)) : Color.White;

        BackColor = background;
        _ticketCardsPanel.BackColor = background;

        var rootLayout = Controls.OfType<TableLayoutPanel>().FirstOrDefault();
        if (rootLayout is not null)
        {
            rootLayout.BackColor = background;
        }

        _searchSurface.BackColor = input;
        _searchBox.BackColor = input;
        _searchBox.ForeColor = text;
        _searchBox.BorderStyle = BorderStyle.None;
        _searchBox.Font = UiFont(9F);
        _clearSearchButton.BackColor = input;
        _clearSearchButton.ForeColor = muted;
        _priorityFilter.BackColor = isDark ? Color.FromArgb(58, 58, 60) : Color.FromArgb(235, 235, 240);
        StylePriorityFilterButtons();

        _ticketListView.BackColor = panel;
        _ticketListView.ForeColor = text;
        _ticketListView.BorderStyle = BorderStyle.None;
        _detailPanel.BackColor = panel;
        _detailPanel.ForeColor = text;
        _detailPanel.BorderStyle = BorderStyle.None;
        _detailPanel.Padding = new Padding(16);
        _detailTitle.ForeColor = text;
        _detailMeta.ForeColor = muted;
        _detailDescription.BackColor = isDark ? panelSoft : Color.FromArgb(248, 250, 252);
        _detailDescription.ForeColor = text;
        _detailTrendPanel.BackColor = isDark ? (isHyper ? Color.FromArgb(12, 17, 30) : Color.FromArgb(11, 18, 32)) : Color.FromArgb(248, 250, 252);
        _detailTrendPanel.BorderStyle = BorderStyle.None;

        foreach (var metricTile in _detailMetricsPanel.Controls.OfType<Panel>())
        {
            metricTile.BackColor = isDark ? (isHyper ? Color.FromArgb(25, 31, 48) : Color.FromArgb(58, 58, 60)) : Color.FromArgb(248, 248, 250);
            metricTile.BorderStyle = BorderStyle.None;
            foreach (var child in metricTile.Controls)
            {
                if (child is Label label)
                {
                    label.ForeColor = isDark ? (isHyper ? Color.FromArgb(191, 219, 254) : Color.FromArgb(148, 163, 184)) : Color.FromArgb(107, 114, 128);
                    if (label.Font.Size >= 16)
                    {
                        label.ForeColor = label.ForeColor == Color.FromArgb(148, 163, 184) || label.ForeColor == Color.FromArgb(191, 219, 254)
                            ? Color.FromArgb(96, 165, 250)
                            : label.ForeColor;
                    }
                }
            }
        }

        _refreshButton.BackColor = _primaryColor;
        _refreshButton.ForeColor = Color.White;
        _refreshButton.FlatAppearance.BorderSize = 0;
        SetButtonStyle(_detailActionButton, isDark ? (isHyper ? Color.FromArgb(96, 165, 250) : Color.FromArgb(59, 130, 246)) : Color.FromArgb(37, 99, 235), Color.White, isDark ? (isHyper ? Color.FromArgb(59, 130, 246) : Color.FromArgb(29, 78, 216)) : Color.FromArgb(30, 64, 175));

        _headerPanel.BackColor = panel;
        _headerPanel.ForeColor = text;
        _statusLabel.ForeColor = muted;
        _lastUpdateLabel.ForeColor = muted;
        foreach (var label in GetDescendantControls(_headerPanel).OfType<Label>())
        {
            if (label == _connectionLabel)
            {
                continue;
            }

            label.ForeColor = label.Name switch
            {
                "ConnectionIndicator" => _successColor,
                "BrandSubtitle" or "UserLabel" => muted,
                "StatusLabel" or "LastUpdateLabel" => muted,
                _ => text
            };
        }
        _connectionLabel.ForeColor = _databaseUnavailable ? _dangerColor : _successColor;
        _connectionLabel.BackColor = isDark
            ? (_databaseUnavailable ? Color.FromArgb(74, 35, 35) : Color.FromArgb(35, 72, 48))
            : (_databaseUnavailable ? Color.FromArgb(255, 235, 235) : Color.FromArgb(232, 247, 236));
        _searchSurface.Invalidate();

        _detailDescription.BorderStyle = BorderStyle.None;
        StyleTicketListItems();
        StyleTicketCards();
        _detailTrendPanel.Invalidate();
    }

    private void StyleTicketCards()
    {
        var cardColor = _darkTheme ? Color.FromArgb(44, 44, 46) : Color.White;
        var textColor = _darkTheme ? Color.FromArgb(242, 242, 247) : Color.FromArgb(28, 28, 30);
        var mutedColor = _darkTheme ? Color.FromArgb(174, 174, 178) : Color.FromArgb(110, 110, 115);

        foreach (Control card in _ticketCardsPanel.Controls)
        {
            card.BackColor = cardColor;
            foreach (var label in GetDescendantControls(card).OfType<Label>())
            {
                if (label.Name == "StatusBadge" || label.Name == "PriorityBadge")
                {
                    var accent = label.Tag is Color color ? color : _primaryColor;
                    label.BackColor = BlendColor(accent, cardColor, _darkTheme ? 0.22 : 0.12);
                    label.ForeColor = _darkTheme
                        ? BlendColor(accent, Color.White, 0.28)
                        : BlendColor(accent, Color.FromArgb(28, 28, 30), 0.18);
                    continue;
                }

                label.ForeColor = label.Name is "TicketId" or "TicketAge" or "TicketMeta" or "TicketChevron"
                    ? mutedColor
                    : textColor;
            }
        }
    }

    private void StylePriorityFilterButtons()
    {
        var trackColor = _darkTheme ? Color.FromArgb(58, 58, 60) : Color.FromArgb(235, 235, 240);
        var selectedColor = _darkTheme ? Color.FromArgb(78, 78, 82) : Color.White;
        _priorityFilter.BackColor = trackColor;

        foreach (var button in _priorityFilterButtons)
        {
            var isSelected = string.Equals(
                button.Tag as string,
                _selectedPriorityFilter,
                StringComparison.Ordinal);
            button.BackColor = isSelected ? selectedColor : trackColor;
            button.ForeColor = isSelected
                ? (_darkTheme ? Color.FromArgb(10, 132, 255) : Color.FromArgb(0, 98, 204))
                : (_darkTheme ? Color.FromArgb(174, 174, 178) : Color.FromArgb(99, 99, 102));
            button.AccessibleDescription = isSelected ? "Selecionado" : null;
        }
    }

    private static Color BlendColor(Color color, Color background, double backgroundWeight)
    {
        var colorWeight = 1d - backgroundWeight;
        return Color.FromArgb(
            (int)Math.Round(color.R * colorWeight + background.R * backgroundWeight),
            (int)Math.Round(color.G * colorWeight + background.G * backgroundWeight),
            (int)Math.Round(color.B * colorWeight + background.B * backgroundWeight));
    }

    private static IEnumerable<Control> GetDescendantControls(Control parent)
    {
        foreach (Control child in parent.Controls)
        {
            yield return child;
            foreach (var descendant in GetDescendantControls(child))
            {
                yield return descendant;
            }
        }
    }

    private void DrawGridHeader(object? sender, DrawListViewColumnHeaderEventArgs e)
    {
        using var background = new SolidBrush(_darkTheme ? Color.FromArgb(21, 38, 64) : Color.FromArgb(226, 232, 240));
        e.Graphics.FillRectangle(background, e.Bounds);
        var headerText = e.Header?.Text ?? string.Empty;
        using var brush = new SolidBrush(_darkTheme ? Color.FromArgb(203, 213, 225) : Color.FromArgb(31, 41, 55));
        using var font = new Font("Segoe UI", 9F, FontStyle.Bold);
        using var format = new StringFormat { Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Center };
        e.Graphics.DrawString(headerText, font, brush, new RectangleF(e.Bounds.X + 10, e.Bounds.Y, e.Bounds.Width - 10, e.Bounds.Height), format);
    }

    private void DrawGridItem(object? sender, DrawListViewItemEventArgs e)
    {
        var backgroundColor = e.Item.Selected
            ? (_darkTheme ? Color.FromArgb(30, 64, 175) : Color.FromArgb(219, 234, 254))
            : (_darkTheme ? Color.FromArgb(15, 27, 47) : Color.White);

        using var background = new SolidBrush(backgroundColor);
        e.Graphics.FillRectangle(background, e.Bounds);
        e.DrawDefault = false;
    }

    private void DrawGridSubItem(object? sender, DrawListViewSubItemEventArgs e)
    {
        var selected = e.Item?.Selected ?? false;
        var backgroundColor = selected
            ? (_darkTheme ? Color.FromArgb(30, 64, 175) : Color.FromArgb(219, 234, 254))
            : (_darkTheme ? Color.FromArgb(15, 27, 47) : Color.White);
        var foregroundColor = selected
            ? Color.White
            : (_darkTheme ? Color.FromArgb(226, 232, 240) : Color.FromArgb(31, 41, 55));

        if (e.ColumnIndex == 3 && e.SubItem is not null)
        {
            backgroundColor = selected
                ? Color.FromArgb(30, 64, 175)
                : GetStatusColor(GetTicketStatusFromText(e.SubItem.Text));
        }

        using var background = new SolidBrush(backgroundColor);
        using var foreground = new SolidBrush(foregroundColor);
        using var font = new Font("Segoe UI", 9.5F, e.ColumnIndex == 1 ? FontStyle.Regular : FontStyle.Bold);
        e.Graphics.FillRectangle(background, e.Bounds);

        var bounds = new Rectangle(e.Bounds.X + 10, e.Bounds.Y, e.Bounds.Width - 14, e.Bounds.Height);
        if (e.ColumnIndex == 2 && e.Item?.SubItems.Count > 2)
        {
            using var marker = new SolidBrush(GetPriorityColor(TicketPriorityHelper.GetPriorityLevel(e.Item.SubItems[2].Text)));
            e.Graphics.FillRectangle(marker, new Rectangle(e.Bounds.X + 4, e.Bounds.Y + 9, 4, Math.Max(8, e.Bounds.Height - 18)));
        }

        using var format = new StringFormat { Alignment = e.ColumnIndex == 6 ? StringAlignment.Center : StringAlignment.Near, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter };
        e.Graphics.DrawString(e.SubItem?.Text ?? string.Empty, font, foreground, bounds, format);
    }

    private static TicketStatus GetTicketStatusFromText(string text)
    {
        return text switch
        {
            "Na fila" => TicketStatus.Pending,
            "Resolvido" => TicketStatus.Resolved,
            "Fechado" => TicketStatus.Closed,
            _ => TicketStatus.Unknown
        };
    }

    private void ToggleNotificationPanel()
    {
        _notificationPanel.Visible = !_notificationPanel.Visible;
        if (_notificationPanel.Visible)
        {
            _menuPanel.Visible = false;
            RefreshNotificationPanel();
            _notificationPanel.BringToFront();
        }
    }

    private void RefreshNotificationPanel()
    {
        _notificationPanel.Controls.Clear();

        var title = new Label
        {
            Text = $"Notificações ({_notifications.Count})",
            Dock = DockStyle.Top,
            Height = 28,
            Font = UiFont(11F, FontStyle.Bold),
            ForeColor = _textColor
        };
        _notificationPanel.Controls.Add(title);

        if (_notifications.Count == 0)
        {
            _notificationPanel.Controls.Add(new Label
            {
                Text = "Nenhuma atualização exige atenção.",
                Dock = DockStyle.Top,
                Height = 44,
                Font = UiFont(9F),
                ForeColor = _mutedColor,
                Padding = new Padding(0, 8, 0, 0)
            });
            return;
        }

        var listPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoScroll = true,
            BackColor = Color.Transparent,
            Padding = new Padding(0, 4, 0, 0)
        };

        foreach (var notification in _notifications.Take(8))
        {
            var actionInfo = TicketActionClassifier.Classify(
                new TicketItem(notification.TicketId, notification.Title, GetTicketStatusFromText(notification.StatusText), 2));
            var item = new Button
            {
                Text = $"#{notification.TicketId}  {notification.Title}\n{notification.Reason}",
                Width = 268,
                Height = 54,
                TextAlign = ContentAlignment.MiddleLeft,
                BackColor = actionInfo.ShouldNotify ? Color.FromArgb(255, 247, 237) : Color.FromArgb(248, 250, 252),
                ForeColor = _textColor,
                FlatStyle = FlatStyle.Flat,
                Font = UiFont(8.5F),
                Tag = notification.TicketId,
                Margin = new Padding(0, 0, 0, 5),
                Cursor = Cursors.Hand
            };
            item.FlatAppearance.BorderSize = 0;
            item.Click += (_, _) =>
            {
                var ticketId = (int)item.Tag!;
                _notificationPanel.Visible = false;
                SelectTicket(ticketId);
            };
            listPanel.Controls.Add(item);
        }

        _notificationPanel.Controls.Add(listPanel);
    }

    private void RegisterTicketNotifications(IReadOnlyCollection<TicketItem> tickets)
    {
        foreach (var ticket in tickets)
        {
            var isNew = !_observedTicketStatuses.ContainsKey(ticket.Id);
            _observedTicketStatuses[ticket.Id] = ticket.Status;

            if (!TicketNotificationPolicy.ShouldNotify(_hasCompletedInitialPoll, isNew))
            {
                continue;
            }

            var actionInfo = TicketActionClassifier.Classify(ticket);

            _notifications.Insert(0, new TicketNotification(
                ticket.Id,
                ticket.Title,
                GetStatusText(ticket.Status),
                actionInfo.Reason,
                actionInfo.Category,
                DateTime.Now));

            if (_notifications.Count > 30)
            {
                _notifications.RemoveAt(_notifications.Count - 1);
            }

            ShowTicketBalloon(ticket, actionInfo);
        }

        _notificationButton.Text = $"Sino {_notifications.Count}";
        RefreshNotificationPanel();
        UpdateDashboard();
    }

    private void ShowTicketBalloon(TicketItem ticket, TicketActionInfo actionInfo)
    {
        var priority = TicketPriorityHelper.GetPriorityLevel(ticket.Priority);
        _notifyIcon.BalloonTipTitle = actionInfo.Label;
        _notifyIcon.BalloonTipText = $"#{ticket.Id} - {ticket.Title}\n{actionInfo.Reason}";
        _notifyIcon.ShowBalloonTip(priority is TicketPriorityLevel.High or TicketPriorityLevel.Critical ? 7000 : 5000);
    }

    private void SetConnectionIndicator(bool connected)
    {
        _databaseUnavailable = !connected;
        _connectionLabel.Text = connected ? "● Conectado" : "● Offline";
        _connectionLabel.ForeColor = connected ? _successColor : _dangerColor;
        _connectionLabel.BackColor = _darkTheme
            ? (connected ? Color.FromArgb(35, 72, 48) : Color.FromArgb(74, 35, 35))
            : (connected ? Color.FromArgb(232, 247, 236) : Color.FromArgb(255, 235, 235));
    }

    private async Task PollAndNotifyAsync()
    {
        if (!await _pollGate.WaitAsync(0))
        {
            return;
        }

        try
        {
            var authenticatedUser = await AuthenticateCurrentUserAsync();
            if (authenticatedUser is null)
            {
                _notifyIcon.Text = "IT Support Monitor: autenticação falhou";
                return;
            }

            var tickets = await _ticketMonitorService.PollAsync(_userProfile);
            var connectionRecovered = _databaseUnavailable;
            SetConnectionIndicator(connected: true);
            var openTickets = FilterOpenTickets(tickets);
            RefreshTicketList(openTickets);
            if (connectionRecovered)
            {
                _notifyIcon.BalloonTipTitle = "Conexão restabelecida";
                _notifyIcon.BalloonTipText = "O monitoramento do banco de dados foi retomado.";
                _notifyIcon.ShowBalloonTip(4000);
            }

            if (openTickets.Count == 0)
            {
                _hasCompletedInitialPoll = true;
                _notifyIcon.Text = "IT Support Monitor: nenhum chamado aberto";
                return;
            }

            _notifyIcon.Text = $"{AppReleaseInfo.DisplayName}: {openTickets.Count} chamado(s) em aberto";

            RegisterTicketNotifications(openTickets);
            _hasCompletedInitialPoll = true;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[ticket-alert] PollAndNotifyAsync failed: {ex}");

            _statusLabel.Text = DatabaseErrorMessages.Describe(ex);
            if (!_databaseUnavailable)
            {
                _notifyIcon.BalloonTipTitle = "Falha de conexão";
                _notifyIcon.BalloonTipText = DatabaseErrorMessages.Describe(ex);
                _notifyIcon.ShowBalloonTip(6000);
            }
            SetConnectionIndicator(connected: false);
            UpdateDashboard(DatabaseErrorMessages.Describe(ex));
        }
        finally
        {
            _pollGate.Release();
        }
    }
}
