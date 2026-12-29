using System.Net.Http;
using System.Diagnostics;
using System.Security.Cryptography;

namespace TicketAlert;

public sealed class UpdateCheckResult
{
    public bool HasUpdate { get; init; }
    public string CurrentVersion { get; init; } = "1.0.0";
    public string LatestVersion { get; init; } = "1.0.0";
    public string ReleaseNotes { get; init; } = string.Empty;
    public string DownloadUrl { get; init; } = string.Empty;
    public string Sha256 { get; init; } = string.Empty;
    public string Message { get; init; } = string.Empty;
}

public sealed class AppUpdateChecker
{
    private readonly HttpClient _httpClient;
    private readonly string _manifestUrl;
    private readonly string _currentVersion;

    public AppUpdateChecker(string manifestUrl, string currentVersion, HttpClient? httpClient = null)
    {
        _manifestUrl = manifestUrl;
        _currentVersion = currentVersion;
        _httpClient = httpClient ?? new HttpClient();
    }

    public async Task<UpdateCheckResult> CheckAsync()
    {
        if (string.IsNullOrWhiteSpace(_manifestUrl))
        {
            return new UpdateCheckResult
            {
                CurrentVersion = _currentVersion,
                LatestVersion = _currentVersion,
                Message = "Atualizações automáticas não estão configuradas para esta instalação."
            };
        }

        try
        {
            string json;
            if (File.Exists(_manifestUrl))
            {
                json = await File.ReadAllTextAsync(_manifestUrl);
            }
            else
            {
                if (!Uri.TryCreate(_manifestUrl, UriKind.Absolute, out var manifestUri)
                    || manifestUri.Scheme != Uri.UriSchemeHttps)
                {
                    return new UpdateCheckResult
                    {
                        HasUpdate = false,
                        CurrentVersion = _currentVersion,
                        LatestVersion = _currentVersion,
                        Message = "O endereço do manifesto de atualização não é seguro."
                    };
                }

                using var response = await _httpClient.GetAsync(_manifestUrl, HttpCompletionOption.ResponseHeadersRead);
                if (!response.IsSuccessStatusCode)
                {
                    return new UpdateCheckResult
                    {
                        HasUpdate = false,
                        CurrentVersion = _currentVersion,
                        LatestVersion = _currentVersion,
                        Message = "Não foi possível verificar atualizações no momento."
                    };
                }

                json = await response.Content.ReadAsStringAsync();
            }

            var manifest = UpdateManifest.FromJson(json);
            if (manifest is null)
            {
                return new UpdateCheckResult
                {
                    HasUpdate = false,
                    CurrentVersion = _currentVersion,
                    LatestVersion = _currentVersion,
                    Message = "Manifesto de atualização inválido."
                };
            }

            var hasUpdate = UpdateVersionComparer.IsNewer(manifest.Version, _currentVersion);

            return new UpdateCheckResult
            {
                HasUpdate = hasUpdate,
                CurrentVersion = _currentVersion,
                LatestVersion = manifest.Version,
                ReleaseNotes = manifest.ReleaseNotes,
                DownloadUrl = manifest.DownloadUrl,
                Sha256 = manifest.Sha256,
                Message = hasUpdate ? "Uma nova versão está disponível." : "Você já está na versão mais recente."
            };
        }
        catch (Exception exception)
        {
            AppLog.Write(exception);
            return new UpdateCheckResult
            {
                HasUpdate = false,
                CurrentVersion = _currentVersion,
                LatestVersion = _currentVersion,
                Message = "Erro ao consultar o servidor de atualizações."
            };
        }
    }

    public async Task<string> DownloadInstallerAsync(UpdateCheckResult update, CancellationToken cancellationToken = default)
    {
        if (!update.HasUpdate || string.IsNullOrWhiteSpace(update.DownloadUrl))
        {
            throw new InvalidOperationException("Não há um instalador de atualização disponível.");
        }

        if (File.Exists(update.DownloadUrl))
        {
            var localInstallerPath = Path.Combine(
                Path.GetTempPath(),
                "ticket-alert",
                "updates",
                Path.GetFileName(update.DownloadUrl));
            Directory.CreateDirectory(Path.GetDirectoryName(localInstallerPath)!);
            File.Copy(update.DownloadUrl, localInstallerPath, overwrite: true);
            await ValidateInstallerHashAsync(localInstallerPath, update.Sha256, cancellationToken);
            return localInstallerPath;
        }

        if (!Uri.TryCreate(update.DownloadUrl, UriKind.Absolute, out var downloadUri)
            || downloadUri.Scheme != Uri.UriSchemeHttps)
        {
            throw new InvalidOperationException("O endereço do instalador não é seguro.");
        }

        var fileName = Path.GetFileName(downloadUri.LocalPath);
        if (string.IsNullOrWhiteSpace(fileName) || !fileName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("O manifesto não aponta para um instalador .exe válido.");
        }

        var updateDirectory = Path.Combine(Path.GetTempPath(), "ticket-alert", "updates");
        Directory.CreateDirectory(updateDirectory);
        var installerPath = Path.Combine(updateDirectory, fileName);

        using var response = await _httpClient.GetAsync(downloadUri, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        response.EnsureSuccessStatusCode();

        await using var source = await response.Content.ReadAsStreamAsync(cancellationToken);
        await using var destination = File.Create(installerPath);
        await source.CopyToAsync(destination, cancellationToken);

        await ValidateInstallerHashAsync(installerPath, update.Sha256, cancellationToken);

        return installerPath;
    }

    private static async Task ValidateInstallerHashAsync(string installerPath, string expectedHash, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(expectedHash))
        {
            return;
        }

        await using var installer = File.OpenRead(installerPath);
        var actualHash = Convert.ToHexString(await SHA256.HashDataAsync(installer, cancellationToken));
        if (!actualHash.Equals(expectedHash.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            File.Delete(installerPath);
            throw new InvalidOperationException("A assinatura SHA-256 do instalador não confere.");
        }
    }

    public static void LaunchInstaller(string installerPath)
    {
        if (!File.Exists(installerPath))
        {
            throw new FileNotFoundException("O instalador baixado não foi encontrado.", installerPath);
        }

        Process.Start(new ProcessStartInfo
        {
            FileName = installerPath,
            UseShellExecute = true
        });
    }
}
