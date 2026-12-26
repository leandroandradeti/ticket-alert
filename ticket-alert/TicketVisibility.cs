namespace TicketAlert;

public static class TicketVisibility
{
    public static bool CanView(TicketItem ticket, UserProfile? userProfile)
    {
        if (userProfile is null || userProfile.Role == UserRole.Admin)
        {
            return true;
        }

        return userProfile.UserId > 0
            && (ticket.OpenedById == userProfile.UserId
                || ticket.OperatorId == userProfile.UserId
                || ticket.ResponsibleId == userProfile.UserId);
    }
}
