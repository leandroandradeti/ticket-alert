using MySqlConnector;

namespace TicketAlert;

public interface ITicketMonitorSource
{
    Task<List<TicketItem>> PollAsync(UserProfile? userProfile = null);
}

public sealed class MySqlTicketMonitorService : ITicketMonitorSource
{
    private readonly string _connectionString;

    public MySqlTicketMonitorService(string connectionString)
    {
        _connectionString = string.IsNullOrWhiteSpace(connectionString)
            ? throw new ArgumentException("Connection string is required.", nameof(connectionString))
            : connectionString;
    }

    public async Task<List<TicketItem>> PollAsync(UserProfile? userProfile = null)
    {
        var sql = BuildQuery(userProfile);

        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync();

        await using var command = new MySqlCommand(sql, connection);

        if (userProfile?.Role == UserRole.Common && userProfile.UserId > 0)
        {
            command.Parameters.AddWithValue("@userId", userProfile.UserId);
        }

        command.Parameters.AddWithValue("@limit", 100);

        await using var reader = await command.ExecuteReaderAsync();

        var items = new List<TicketItem>();

        while (await reader.ReadAsync())
        {
            var id = reader.GetInt32("id");
            var title = reader.GetString("titulo");
            var description = reader.GetString("descricao");
            var status = reader.GetString("status_nome");
            var priority = reader.IsDBNull(reader.GetOrdinal("prioridade")) ? 2 : reader.GetInt32("prioridade");
            var operatorId = reader.IsDBNull(reader.GetOrdinal("operador_id")) ? 0 : reader.GetInt32("operador_id");
            var openedById = reader.IsDBNull(reader.GetOrdinal("solicitante_id")) ? 0 : reader.GetInt32("solicitante_id");
            var responsibleId = reader.IsDBNull(reader.GetOrdinal("responsavel_id")) ? 0 : reader.GetInt32("responsavel_id");
            var openedAt = ReadDateTime(reader, "data_abertura") ?? DateTime.MinValue;
            var closedAt = ReadDateTime(reader, "data_fechamento");

            items.Add(new TicketItem(
                id,
                title,
                description,
                ParseStatus(status),
                priority,
                operatorId,
                openedById,
                openedAt,
                closedAt,
                responsibleId));
        }

        return items.Where(ticket => TicketVisibility.CanView(ticket, userProfile)).ToList();
    }

    public async Task<List<TicketComment>> PollRecentCommentsAsync(IReadOnlyCollection<int> visibleTicketIds)
    {
        var ticketIds = visibleTicketIds.Where(id => id > 0).Distinct().ToArray();
        if (ticketIds.Length == 0)
        {
            return new List<TicketComment>();
        }

        var parameterNames = ticketIds.Select((_, index) => $"@ticketId{index}").ToArray();
        var sql = $@"
            SELECT c.id,
                   c.ocorrencia_id AS ticket_id,
                   o.titulo,
                   u.nome AS autor,
                   c.comentario,
                   c.data_criacao
            FROM comentarios c
            INNER JOIN ocorrencias o ON o.id = c.ocorrencia_id
            INNER JOIN usuarios u ON u.id = c.usuario_id
            WHERE c.ocorrencia_id IN ({string.Join(", ", parameterNames)})
              AND c.data_criacao >= @since
            ORDER BY c.data_criacao DESC
            LIMIT @limit;";

        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync();
        await using var command = new MySqlCommand(sql, connection);
        for (var index = 0; index < ticketIds.Length; index++)
        {
            command.Parameters.AddWithValue(parameterNames[index], ticketIds[index]);
        }

        command.Parameters.AddWithValue("@since", DateTime.Now.AddDays(-30));
        command.Parameters.AddWithValue("@limit", 100);

        await using var reader = await command.ExecuteReaderAsync();
        var comments = new List<TicketComment>();
        while (await reader.ReadAsync())
        {
            comments.Add(new TicketComment(
                reader.GetInt64("id"),
                reader.GetInt32("ticket_id"),
                reader.GetString("titulo"),
                reader.GetString("autor"),
                reader.GetString("comentario"),
                ReadDateTime(reader, "data_criacao") ?? DateTime.MinValue));
        }

        return comments;
    }

    public static string BuildQuery(UserProfile? userProfile)
    {
        var sql = @"
            SELECT o.id,
                   o.titulo,
                   COALESCE(o.descricao, 'Sem descrição') AS descricao,
                   st.nome AS status_nome,
                   o.prioridade,
                   o.operador_id,
                   o.solicitante_id,
                   o.responsavel_id,
                   o.data_abertura,
                   o.data_fechamento
            FROM ocorrencias o
            INNER JOIN `status` st ON st.id = o.status_id
            WHERE o.data_fechamento IS NULL";

        if (userProfile?.Role == UserRole.Common && userProfile.UserId > 0)
        {
            sql += @"
              AND (o.solicitante_id = @userId OR o.operador_id = @userId OR o.responsavel_id = @userId)";
        }

        sql += @"
            ORDER BY o.prioridade ASC, o.data_abertura DESC
            LIMIT @limit;";
        return sql;
    }

    public static DateTime? TryParseDateTime(string? rawValue)
    {
        if (string.IsNullOrWhiteSpace(rawValue))
        {
            return null;
        }

        var value = rawValue.Trim();
        if (value.Equals("0000-00-00", StringComparison.OrdinalIgnoreCase)
            || value.Equals("0000-00-00 00:00:00", StringComparison.OrdinalIgnoreCase)
            || value.Equals("0000-00-00 00:00:00.000000", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return DateTime.TryParse(value, out var dateValue) ? dateValue : null;
    }

    private static DateTime? ReadDateTime(MySqlDataReader reader, string columnName)
    {
        var ordinal = reader.GetOrdinal(columnName);
        if (reader.IsDBNull(ordinal))
        {
            return null;
        }

        var value = reader.GetValue(ordinal);
        return value switch
        {
            DateTime dateTime => dateTime,
            DateTimeOffset dateTimeOffset => dateTimeOffset.DateTime,
            _ => TryParseDateTime(Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture))
        };
    }

    public static TicketStatus ParseStatus(string? status)
    {
        return status?.Trim().ToLowerInvariant() switch
        {
            "aberto" or "em atendimento" => TicketStatus.Open,
            "pendente" => TicketStatus.Pending,
            "resolvido" => TicketStatus.Resolved,
            "fechado" => TicketStatus.Closed,
            _ => TicketStatus.Unknown
        };
    }
}

public sealed record TicketComment(
    long Id,
    int TicketId,
    string TicketTitle,
    string Author,
    string Text,
    DateTime CreatedAt);
