namespace TicketAlert;

public sealed record TicketNotification(
    int TicketId,
    string Title,
    string StatusText,
    string Reason,
    TicketActionCategory Category,
    DateTime CreatedAt);