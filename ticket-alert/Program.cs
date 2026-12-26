namespace TicketAlert;

static class Program
{
    [STAThread]
    static void Main()
    {
        ApplicationConfiguration.Initialize();
        try
        {
            Application.Run(new Form1());
        }
        catch (Exception exception)
        {
            AppLog.Write(exception);
            Environment.ExitCode = 1;
        }
    }
}