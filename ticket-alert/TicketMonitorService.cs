using System.Net.Http.Json;

namespace TicketAlert;

public sealed class TicketMonitorService
{
    private readonly HttpClient _httpClient;
    private readonly string _apiUrl;

    public TicketMonitorService(HttpClient httpClient, string apiUrl)
    {
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        _apiUrl = string.IsNullOrWhiteSpace(apiUrl) ? throw new ArgumentException("API URL is required.", nameof(apiUrl)) : apiUrl;
    }

    public async Task<List<TicketItem>> PollAsync()
    {
        using var response = await _httpClient.GetAsync(_apiUrl);
        response.EnsureSuccessStatusCode();

        var payload = await response.Content.ReadFromJsonAsync<TicketApiResponse>();
        var tickets = payload?.Tickets ?? new();

        return tickets
            .Select(ticket => new TicketItem(
                ticket.Id,
                ticket.Title ?? "Sem título",
                ParseStatus(ticket.Status),
                ticket.Priority ?? "normal"))
            .ToList();
    }

    private static TicketStatus ParseStatus(string? status)
    {
        if (string.IsNullOrWhiteSpace(status))
        {
            return TicketStatus.Unknown;
        }

        return status.Trim().ToLowerInvariant() switch
        {
            "open" => TicketStatus.Open,
            "resolved" => TicketStatus.Resolved,
            "pending" => TicketStatus.Pending,
            "closed" => TicketStatus.Closed,
            _ => TicketStatus.Unknown
        };
    }

    private sealed class TicketApiResponse
    {
        public List<TicketDto> Tickets { get; set; } = new();
    }

    private sealed class TicketDto
    {
        public int Id { get; set; }
        public string? Title { get; set; }
        public string? Status { get; set; }
        public string? Priority { get; set; }
    }
}
