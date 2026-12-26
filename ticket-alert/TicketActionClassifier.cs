namespace TicketAlert;

public enum TicketActionCategory
{
    MyAction,
    UserWaiting,
    TechnicalInProgress,
    SupplierWaiting,
    History
}

public sealed record TicketActionInfo(
    TicketActionCategory Category,
    string Label,
    string Reason,
    bool ShouldNotify,
    bool IsHidden);

public static class TicketActionClassifier
{
    public static TicketActionInfo Classify(TicketItem ticket)
    {
        return ticket.Status switch
        {
            TicketStatus.Pending => new(
                TicketActionCategory.MyAction,
                "Minha ação",
                "Aguardando atendimento da área técnica",
                true,
                false),
            TicketStatus.Resolved => new(
                TicketActionCategory.UserWaiting,
                "Usuário aguarda",
                "Aguardando feedback do usuário",
                true,
                false),
            TicketStatus.Open => new(
                TicketActionCategory.TechnicalInProgress,
                "Em andamento",
                "Chamado em atendimento pela área técnica",
                false,
                false),
            TicketStatus.Closed => new(
                TicketActionCategory.History,
                "Histórico",
                "Chamado encerrado",
                false,
                true),
            _ => new(
                TicketActionCategory.TechnicalInProgress,
                "Acompanhar",
                "Status do chamado não identificado",
                false,
                false)
        };
    }
}