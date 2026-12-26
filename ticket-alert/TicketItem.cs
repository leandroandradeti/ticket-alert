namespace TicketAlert;

public enum TicketStatus
{
    Unknown,
    Open,
    Pending,
    Resolved,
    Closed
}

public sealed class TicketItem
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;             // Descrição do problema
    public string Description { get; set; } = string.Empty;        // Descrição da ocorrência
    public TicketStatus Status { get; set; }                       // Status do chamado
    public int Priority { get; set; }                              // Prioridade (0=crítica, 1=alta, 2=normal, etc.)
    public int OperatorId { get; set; }                            // ID do operador
    public int OpenedById { get; set; }                            // ID de quem abriu
    public int ResponsibleId { get; set; }
    public DateTime OpenedAt { get; set; }                         // Data de abertura
    public DateTime? ClosedAt { get; set; }                        // Data de fechamento (null se aberto)

    public TicketItem(int id, string title, TicketStatus status, int priority)
        : this(id, title, string.Empty, status, priority, 0, 0, DateTime.MinValue, null)
    {
    }

    public TicketItem(int id, string title, TicketStatus status, string priority)
        : this(id, title, string.Empty, status, PriorityToInt(priority), 0, 0, DateTime.MinValue, null)
    {
    }

    private static int PriorityToInt(string rawPriority)
    {
        var level = TicketPriorityHelper.GetPriorityLevel(rawPriority);
        return level switch
        {
            TicketPriorityLevel.Critical => 0,
            TicketPriorityLevel.High => 1,
            TicketPriorityLevel.Normal => 2,
            _ => 4
        };
    }

    public TicketItem(
        int id,
        string title,
        string description,
        TicketStatus status,
        int priority,
        int operatorId,
        int openedById,
        DateTime openedAt,
        DateTime? closedAt,
        int responsibleId = 0)
    {
        Id = id;
        Title = title;
        Description = description;
        Status = status;
        Priority = priority;
        OperatorId = operatorId;
        OpenedById = openedById;
        ResponsibleId = responsibleId;
        OpenedAt = openedAt;
        ClosedAt = closedAt;
    }
}
