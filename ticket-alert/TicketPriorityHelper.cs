namespace TicketAlert;

public enum TicketPriorityLevel
{
    Low,
    Normal,
    High,
    Critical
}

public static class TicketPriorityHelper
{
    public static TicketPriorityLevel GetPriorityLevel(int priority)
    {
        // 0 = Crítica, 1 = Alta, 2/3 = Normal, 4+ = Baixa
        return priority switch
        {
            0 => TicketPriorityLevel.Critical,
            1 => TicketPriorityLevel.High,
            2 or 3 => TicketPriorityLevel.Normal,
            _ => TicketPriorityLevel.Low
        };
    }

    public static TicketPriorityLevel GetPriorityLevel(string? rawPriority)
    {
        var normalized = rawPriority?.Trim();
        if (string.IsNullOrWhiteSpace(normalized))
        {
            return TicketPriorityLevel.Normal;
        }

        // Tenta parser como inteiro primeiro
        if (int.TryParse(normalized, out var intPriority))
        {
            return GetPriorityLevel(intPriority);
        }

        var lowered = normalized.ToLowerInvariant();

        if (lowered is "critica" or "critical" or "critico" or "0")
        {
            return TicketPriorityLevel.Critical;
        }

        if (lowered is "alta" or "high" or "urgent" or "urgente" or "1")
        {
            return TicketPriorityLevel.High;
        }

        if (lowered is "normal" or "media" or "média" or "medium" or "2" or "3")
        {
            return TicketPriorityLevel.Normal;
        }

        if (lowered is "baixa" or "low" or "4" or "5")
        {
            return TicketPriorityLevel.Low;
        }

        return TicketPriorityLevel.Normal;
    }
}
