namespace TicketAlert;

static class Program
{
    [STAThread]
    static void Main()
    {
        ApplicationConfiguration.Initialize();

        try
        {
            var logoutRequested = true;
            while (logoutRequested)
            {
                logoutRequested = false;
                using var loginForm = new LoginForm();
                if (loginForm.ShowDialog() != DialogResult.OK || loginForm.AuthenticatedUser is null)
                {
                    return;
                }

                using var mainForm = new Form1(loginForm.AuthenticatedUser, loginForm.ConnectionString)
                {
                    Visible = true,
                    ShowInTaskbar = true,
                    WindowState = FormWindowState.Normal
                };

                mainForm.Show();
                Application.Run(mainForm);
                logoutRequested = mainForm.LogoutRequested;
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"Erro ao iniciar o {AppReleaseInfo.DisplayName}.\n\n{ex.Message}\n\nDetalhes:\n{ex}",
                AppReleaseInfo.DisplayName,
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
    }
}