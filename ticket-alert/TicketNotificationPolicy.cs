namespace TicketAlert;

public static class TicketNotificationPolicy
{
    public static bool ShouldNotify(bool initialPollCompleted, bool isNew)
    {
        return initialPollCompleted && isNew;
    }

    public static bool ShouldNotify(bool initialPollCompleted, bool isNew, bool statusChanged)
    {
        return initialPollCompleted && (isNew || statusChanged);
    }
}
