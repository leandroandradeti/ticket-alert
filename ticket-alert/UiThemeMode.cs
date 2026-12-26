namespace TicketAlert;

public enum UiThemeMode
{
    Light,
    Dark,
    Hyper
}

public static class UiThemeModeExtensions
{
    public static UiThemeMode Next(this UiThemeMode current)
    {
        return current switch
        {
            UiThemeMode.Light => UiThemeMode.Dark,
            UiThemeMode.Dark => UiThemeMode.Hyper,
            _ => UiThemeMode.Light
        };
    }

    public static string ToDisplayText(this UiThemeMode current)
    {
        return current switch
        {
            UiThemeMode.Dark => "Escuro",
            UiThemeMode.Hyper => "Hyper",
            _ => "Claro"
        };
    }
}
