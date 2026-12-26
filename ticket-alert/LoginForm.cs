using System.Drawing;
using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Security.Cryptography;
using System.Windows.Forms;
using Microsoft.Win32;

namespace TicketAlert;

public partial class LoginForm : Form
{
    private static readonly string UiFontFamily = FontFamily.Families.Any(family => family.Name == "Segoe UI Variable Text")
        ? "Segoe UI Variable Text"
        : "Segoe UI";
    private AppConfiguration _configuration;
    private string _connectionString;
    private TextBox _txtLogin = null!;
    private TextBox _txtPassword = null!;
    private Button _btnLogin = null!;
    private Label _statusLabel = null!;
    private CheckBox _rememberUserCheckBox = null!;
    private CheckBox _rememberPasswordCheckBox = null!;
    private CheckBox _showPasswordCheckBox = null!;
    private Panel surface = null!;
    private Label title = null!;
    private Label subtitle = null!;
    private Label loginLabel = null!;
    private Label passwordLabel = null!;
    private const string RememberedUserRegistryPath = @"Software\IT Support Monitor";
    private const string RememberedUserValueName = "RememberedUser";
    private const string RememberedPasswordValueName = "RememberedPassword";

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

    public LoginForm()
    {
        var isDesignTime = LicenseManager.UsageMode == LicenseUsageMode.Designtime;

        if (!isDesignTime)
        {
            _configuration = LoadConfiguration();
            _connectionString = GetConnectionString(_configuration);
        }
        else
        {
            _configuration = AppConfiguration.Empty();
            _connectionString = string.Empty;
        }

        InitializeComponent();

        // Runtime-only behavior: event handlers, styling and remembered credentials.
        _showPasswordCheckBox.CheckedChanged += (_, _) =>
        {
            _txtPassword.PasswordChar = _showPasswordCheckBox.Checked ? '\0' : '*';
        };

        _btnLogin.Click += async (_, _) => await LoginAsync();

        _txtPassword.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter)
            {
                _ = LoginAsync();
            }
        };

        ApplyRoundedSurface(_btnLogin, 11, Color.FromArgb(0, 122, 255));

        _txtLogin.Text = LoadRememberedUser();
        _txtPassword.Text = LoadRememberedPassword();
        _rememberPasswordCheckBox.Checked = !string.IsNullOrWhiteSpace(_txtPassword.Text);
        AcceptButton = _btnLogin;
    }

    public UserProfile? AuthenticatedUser { get; private set; }
    public string ConnectionString => _connectionString;

    private async Task LoginAsync()
    {
        var login = _txtLogin.Text.Trim();
        var password = _txtPassword.Text;

        if (string.IsNullOrWhiteSpace(login) || string.IsNullOrWhiteSpace(password))
        {
            _statusLabel.Text = "Informe usuário e senha.";
            return;
        }

        _btnLogin.Enabled = false;
        _statusLabel.Text = "Validando credenciais...";

        try
        {
            AuthenticatedUser = await UserProfile.AuthenticateAsync(_connectionString, login, password);
            if (AuthenticatedUser is null)
            {
                _statusLabel.Text = "Usuário ou senha inválidos.";
                _statusLabel.ForeColor = Color.FromArgb(220, 38, 127);
                _btnLogin.Enabled = true;
                return;
            }

            SaveRememberedCredentials(login, password, _rememberUserCheckBox.Checked, _rememberPasswordCheckBox.Checked);
            DialogResult = DialogResult.OK;
            Close();
        }
        catch (Exception ex)
        {
            _statusLabel.Text = DatabaseErrorMessages.Describe(ex);
            _statusLabel.ForeColor = Color.FromArgb(220, 38, 127);
            _btnLogin.Enabled = true;
        }
    }

    private static string LoadRememberedUser()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RememberedUserRegistryPath, writable: false);
        return key?.GetValue(RememberedUserValueName) as string ?? string.Empty;
    }

    private static string LoadRememberedPassword()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RememberedUserRegistryPath, writable: false);
        var value = key?.GetValue(RememberedPasswordValueName) as string;
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        try
        {
            var protectedBytes = Convert.FromBase64String(value);
            var passwordBytes = ProtectedData.Unprotect(protectedBytes, null, DataProtectionScope.CurrentUser);
            return System.Text.Encoding.UTF8.GetString(passwordBytes);
        }
        catch (FormatException)
        {
            return string.Empty;
        }
        catch (CryptographicException)
        {
            return string.Empty;
        }
    }

    private static void SaveRememberedCredentials(string login, string password, bool rememberUser, bool rememberPassword)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RememberedUserRegistryPath);
        if (key is null)
        {
            return;
        }

        if (rememberUser)
        {
            key.SetValue(RememberedUserValueName, login, RegistryValueKind.String);
        }
        else
        {
            key.DeleteValue(RememberedUserValueName, throwOnMissingValue: false);
        }

        if (rememberPassword)
        {
            var passwordBytes = System.Text.Encoding.UTF8.GetBytes(password);
            var protectedBytes = ProtectedData.Protect(passwordBytes, null, DataProtectionScope.CurrentUser);
            key.SetValue(RememberedPasswordValueName, Convert.ToBase64String(protectedBytes), RegistryValueKind.String);
        }
        else
        {
            key.DeleteValue(RememberedPasswordValueName, throwOnMissingValue: false);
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

    private static string GetConnectionString(AppConfiguration config)
    {
        return config.GetMySqlConnectionString();
    }

    private void LoginForm_Load(object sender, EventArgs e)
    {

    }

    private void _btnLogin_Click(object sender, EventArgs e)
    {

    }

    private void _showPasswordCheckBox_CheckedChanged(object sender, EventArgs e)
    {

    }
}
