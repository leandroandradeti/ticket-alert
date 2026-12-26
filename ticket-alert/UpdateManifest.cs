using System.Text.Json;

namespace TicketAlert;

public sealed class UpdateManifest
{
    public string Version { get; set; } = "1.0.0";
    public string ReleaseNotes { get; set; } = string.Empty;
    public string PackageFileName { get; set; } = string.Empty;
    public string DownloadUrl { get; set; } = string.Empty;
    public string Sha256 { get; set; } = string.Empty;
    public string MsiPackageFileName { get; set; } = string.Empty;
    public string MsiDownloadUrl { get; set; } = string.Empty;
    public string MsiSha256 { get; set; } = string.Empty;
    public string ZipPackageFileName { get; set; } = string.Empty;
    public string ZipDownloadUrl { get; set; } = string.Empty;
    public string ZipSha256 { get; set; } = string.Empty;
    public DateTime PublishedAtUtc { get; set; } = DateTime.UtcNow;
    public bool IsCritical { get; set; }

    public static UpdateManifest? FromJson(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<UpdateManifest>(json, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });
        }
        catch
        {
            return null;
        }
    }
}
