namespace TicketAlert;

public static class UpdateVersionComparer
{
    public static bool IsNewer(string candidateVersion, string currentVersion)
    {
        if (string.IsNullOrWhiteSpace(candidateVersion) || string.IsNullOrWhiteSpace(currentVersion))
        {
            return false;
        }

        var candidate = Parse(candidateVersion);
        var current = Parse(currentVersion);

        if (candidate.Length != current.Length)
        {
            var maxLength = Math.Max(candidate.Length, current.Length);
            Array.Resize(ref candidate, maxLength);
            Array.Resize(ref current, maxLength);
        }

        for (var index = 0; index < candidate.Length; index++)
        {
            var candidatePart = candidate[index];
            var currentPart = current[index];

            if (candidatePart > currentPart)
            {
                return true;
            }

            if (candidatePart < currentPart)
            {
                return false;
            }
        }

        return false;
    }

    private static int[] Parse(string version)
    {
        var clean = version.Trim();
        if (clean.Length > 0 && char.ToLowerInvariant(clean[0]) == 'v')
        {
            clean = clean.Substring(1);
        }

        var pieces = clean.Split('.', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var values = new List<int>();

        foreach (var piece in pieces)
        {
            if (int.TryParse(piece, out var value))
            {
                values.Add(value);
            }
        }

        return values.Count == 0 ? [0] : values.ToArray();
    }
}
