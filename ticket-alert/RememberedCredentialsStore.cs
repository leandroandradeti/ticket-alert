using System.Security.Cryptography;
using System.Text;
using Microsoft.Win32;

namespace TicketAlert;

public sealed record RememberedCredentials(string Username, string Password);

public static class RememberedCredentialsStore
{
    private const string RegistryPath = @"Software\IT Support Monitor";
    private const string UsernameValue = "RememberedUser";
    private const string PasswordValue = "RememberedPassword";

    public static RememberedCredentials Load()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RegistryPath, writable: false);
        var username = key?.GetValue(UsernameValue) as string ?? string.Empty;
        var encodedPassword = key?.GetValue(PasswordValue) as string;
        if (string.IsNullOrWhiteSpace(encodedPassword))
        {
            return new RememberedCredentials(username, string.Empty);
        }

        try
        {
            var encrypted = Convert.FromBase64String(encodedPassword);
            var password = ProtectedData.Unprotect(encrypted, null, DataProtectionScope.CurrentUser);
            return new RememberedCredentials(username, Encoding.UTF8.GetString(password));
        }
        catch (FormatException)
        {
            return new RememberedCredentials(username, string.Empty);
        }
        catch (CryptographicException)
        {
            return new RememberedCredentials(username, string.Empty);
        }
    }

    public static void Save(string username, string password, bool rememberUsername, bool rememberPassword)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RegistryPath);
        if (key is null)
        {
            return;
        }

        if (rememberUsername)
        {
            key.SetValue(UsernameValue, username, RegistryValueKind.String);
        }
        else
        {
            key.DeleteValue(UsernameValue, throwOnMissingValue: false);
        }

        if (rememberPassword)
        {
            var encrypted = ProtectedData.Protect(Encoding.UTF8.GetBytes(password), null, DataProtectionScope.CurrentUser);
            key.SetValue(PasswordValue, Convert.ToBase64String(encrypted), RegistryValueKind.String);
        }
        else
        {
            key.DeleteValue(PasswordValue, throwOnMissingValue: false);
        }
    }
}
