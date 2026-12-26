namespace TicketAlert;

public sealed class AppConfiguration
{
    private readonly Dictionary<string, string> _values;

    private AppConfiguration(Dictionary<string, string> values)
    {
        _values = values;
    }

    public static AppConfiguration Empty()
    {
        return new AppConfiguration(new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase));
    }

    public static AppConfiguration LoadFromFile(string path)
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            return new AppConfiguration(values);
        }

        foreach (var line in File.ReadAllLines(path))
        {
            var trimmed = line.Trim();
            if (string.IsNullOrWhiteSpace(trimmed) || trimmed.StartsWith("#") || trimmed.StartsWith("//"))
            {
                continue;
            }

            var separatorIndex = trimmed.IndexOf('=');
            if (separatorIndex <= 0)
            {
                continue;
            }

            var key = trimmed[..separatorIndex].Trim();
            var value = trimmed[(separatorIndex + 1)..].Trim();

            if (value.Length >= 2 && value.StartsWith('"') && value.EndsWith('"'))
            {
                value = value[1..^1];
            }

            values[key] = value;
        }

        return new AppConfiguration(values);
    }

    public static string? ResolveConfigPath(string? baseDirectory = null, string? currentDirectory = null)
    {
        var directories = new List<string>();

        if (!string.IsNullOrWhiteSpace(baseDirectory)) directories.Add(baseDirectory);
        if (!string.IsNullOrWhiteSpace(currentDirectory)) directories.Add(currentDirectory);

        var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var directory in directories)
        {
            var current = Path.GetFullPath(directory);

            while (!string.IsNullOrWhiteSpace(current) && visited.Add(current))
            {
                var candidate = Path.Combine(current, ".env");
                if (File.Exists(candidate))
                {
                    return candidate;
                }

                var parent = Directory.GetParent(current);
                current = parent?.FullName ?? null;
            }
        }

        return null;
    }

    public string? Get(string key)
    {
        var envValue = Environment.GetEnvironmentVariable(key);
        if (!string.IsNullOrWhiteSpace(envValue))
        {
            return envValue;
        }

        if (_values.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value))
        {
            return value;
        }

        return null;
    }

    public string? GetAny(params string[] keys)
    {
        foreach (var key in keys)
        {
            var value = Get(key);
            if (!string.IsNullOrWhiteSpace(value))
            {
                return value;
            }
        }

        return null;
    }

    public string GetRequired(string key)
    {
        return Get(key) ?? throw new InvalidOperationException($"Configuration key '{key}' was not found.");
    }

    public string GetMySqlConnectionString()
    {
        var connectionString = Get("TICKET_ALERT_CONNECTION_STRING");
        if (!string.IsNullOrWhiteSpace(connectionString))
        {
            try
            {
                return NormalizeConnectionString(connectionString);
            }
            catch (ArgumentException exception)
            {
                throw new InvalidOperationException("A string de conexão MySQL configurada é inválida.", exception);
            }
        }

        var server = GetAny("TICKET_ALERT_DB_SERVER", "DB_HOST", "SQL_SERVER", "MYSQL_HOST", "HOST") ?? "127.0.0.1";
        var database = GetAny("TICKET_ALERT_DB_NAME", "DB_NAME", "SQL_DB", "MYSQL_DATABASE", "DATABASE") ?? "it_support_monitor";
        var user = GetAny("TICKET_ALERT_DB_USER", "DB_USER", "SQL_USER", "MYSQL_USER", "USERNAME") ?? "root";
        var password = GetAny("TICKET_ALERT_DB_PASSWORD", "DB_PASSWORD", "SQL_PASSWD", "MYSQL_PASSWORD", "PASSWORD") ?? string.Empty;
        var portText = GetAny("TICKET_ALERT_DB_PORT", "DB_PORT", "SQL_PORT", "MYSQL_PORT") ?? "3306";

        if (string.IsNullOrWhiteSpace(server) || string.IsNullOrWhiteSpace(database) || string.IsNullOrWhiteSpace(user)
            || !uint.TryParse(portText, out var port) || port is 0 or > 65535)
        {
            throw new InvalidOperationException("A configuração do MySQL é inválida. Verifique servidor, porta, banco e usuário no arquivo .env.");
        }

        var builder = new MySqlConnector.MySqlConnectionStringBuilder
        {
            Server = server,
            Port = port,
            Database = database,
            UserID = user,
            Password = password,
            SslMode = MySqlConnector.MySqlSslMode.None
        };

        return builder.ConnectionString;
    }

    private static string NormalizeConnectionString(string connectionString)
    {
        var builder = new MySqlConnector.MySqlConnectionStringBuilder(connectionString);
        if (string.IsNullOrWhiteSpace(builder.Server) || string.IsNullOrWhiteSpace(builder.Database)
            || string.IsNullOrWhiteSpace(builder.UserID) || builder.Port is 0 or > 65535)
        {
            throw new ArgumentException("Connection string is missing a required MySQL setting.", nameof(connectionString));
        }

        if (builder.Server.Equals("localhost", StringComparison.OrdinalIgnoreCase))
        {
            builder.Server = "127.0.0.1";
        }

        return builder.ConnectionString;
    }
}
