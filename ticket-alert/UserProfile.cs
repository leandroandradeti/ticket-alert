using MySqlConnector;

namespace TicketAlert;

public enum UserRole
{
    Admin,
    Common
}

public sealed class UserProfile
{
    public int UserId { get; set; }
    public string Username { get; set; }
    public string? DisplayName { get; set; }
    public UserRole Role { get; set; }

    public UserProfile(int userId, string username, UserRole role = UserRole.Common, string? displayName = null)
    {
        UserId = userId;
        Username = username;
        Role = role;
        DisplayName = displayName;
    }

    public static UserProfile? CreateFromDatabaseRecord(int userId, string? login, string? displayName, string? role)
    {
        if (userId <= 0 || string.IsNullOrWhiteSpace(login))
        {
            return null;
        }

        var userRole = role?.Trim().ToLowerInvariant() switch
        {
            "admin" => UserRole.Admin,
            "user" => UserRole.Common,
            _ => (UserRole?)null
        };

        return userRole is null
            ? null
            : new UserProfile(userId, login.Trim(), userRole.Value, displayName?.Trim());
    }

    public static async Task<UserProfile?> AuthenticateAsync(string connectionString, string? login, string? password)
    {
        if (string.IsNullOrWhiteSpace(connectionString) || string.IsNullOrWhiteSpace(login) || string.IsNullOrWhiteSpace(password))
        {
            return null;
        }

        const string sql = @"
            SELECT id, usuario, nome, senha, perfil
            FROM usuarios
            WHERE usuario = @login
              AND ativo = 1
            LIMIT 1;";

        await using var connection = new MySqlConnection(connectionString);
        await connection.OpenAsync();

        await using var command = new MySqlCommand(sql, connection);
        command.Parameters.AddWithValue("@login", login.Trim());

        await using var reader = await command.ExecuteReaderAsync();
        if (!await reader.ReadAsync())
        {
            return null;
        }

        var userId = reader.IsDBNull(reader.GetOrdinal("id")) ? 0 : reader.GetInt32("id");
        var storedLogin = reader.IsDBNull(reader.GetOrdinal("usuario")) ? null : reader.GetString("usuario");
        var displayName = reader.IsDBNull(reader.GetOrdinal("nome")) ? null : reader.GetString("nome");
        var passwordHash = reader.IsDBNull(reader.GetOrdinal("senha")) ? null : reader.GetString("senha");
        var role = reader.IsDBNull(reader.GetOrdinal("perfil")) ? null : reader.GetString("perfil");

        if (userId <= 0 || !IsPasswordValid(password, passwordHash))
        {
            return null;
        }

        return CreateFromDatabaseRecord(userId, storedLogin, displayName, role);
    }

    public static bool IsPasswordValid(string? suppliedPassword, string? storedHash)
    {
        if (string.IsNullOrEmpty(suppliedPassword) || string.IsNullOrWhiteSpace(storedHash))
        {
            return false;
        }

        try
        {
            return BCrypt.Net.BCrypt.Verify(suppliedPassword, storedHash.Trim());
        }
        catch (BCrypt.Net.SaltParseException)
        {
            return false;
        }
    }
}
