namespace TicketAlert;

public static class TicketNotificationPolicy
{
    public static bool ShouldNotify(bool initialPollCompleted, bool isNew)
    {
        return initialPollCompleted && isNew;
    }
}
