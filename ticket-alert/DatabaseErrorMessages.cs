namespace TicketAlert;

public static class DatabaseErrorMessages
{
    public static string Describe(Exception exception)
    {
        return exception is MySqlConnector.MySqlException mysqlException
            ? Describe(mysqlException.Number, mysqlException.Message)
            : exception is InvalidOperationException
                ? exception.Message
                : $"Não foi possível acessar o MySQL local. Verifique a configuração e tente novamente. ({exception.Message})";
    }

    public static string Describe(int errorNumber, string? detail = null)
    {
        var message = errorNumber switch
        {
            0 or 1042 or 2002 or 2003 or 2006 or 2013 or 10061 => "MySQL indisponível. Inicie o serviço MySQL e confirme servidor e porta no .env.",
            1044 or 1045 => "Falha de autenticação no MySQL. Confirme o usuário e a senha configurados no .env.",
            1046 => "Configuração inválida: informe o banco it_support_monitor no arquivo .env.",
            1049 => "O banco it_support_monitor não existe. Importe database/schema.sql pelo phpMyAdmin.",
            1146 => "Tabelas ausentes. Importe database/schema.sql e database/seed.sql pelo phpMyAdmin.",
            1054 => "O schema do banco está incompatível. Reimporte database/schema.sql pelo phpMyAdmin.",
            _ => "Falha ao acessar o MySQL local. Verifique o serviço e as configurações do .env."
        };

        return string.IsNullOrWhiteSpace(detail) ? message : $"{message}{Environment.NewLine}{detail}";
    }
}
