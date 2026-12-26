namespace TicketAlert;

public static class AppReleaseInfo
{
    public const string DisplayName = "IT Support Monitor";

    public static string CurrentVersion => typeof(AppReleaseInfo).Assembly.GetName().Version?.ToString(3) ?? "1.0.0";

    public static string ManifestUrl(AppConfiguration configuration)
    {
        return configuration.GetAny("TICKET_ALERT_UPDATE_MANIFEST_URL", "UPDATE_MANIFEST_URL") ?? string.Empty;
    }
}