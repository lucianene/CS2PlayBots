namespace CS2PlayBots;

public static class PlaybotEndpoint
{
    public static string Clean(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return "";
        var text = raw.Trim();
        if (text.Length >= 2 && text[0] == '"' && text[^1] == '"')
            text = text[1..^1].Trim();
        return text;
    }

    /// <summary>
    /// sp_api_round_address is the mod-stats URL. The playbot counter is the sibling path.
    /// </summary>
    public static string? FromStatsUrl(string? statsUrl)
    {
        var text = Clean(statsUrl);
        if (text.Length == 0)
            return null;
        var stats = text.IndexOf("mod-stats", StringComparison.Ordinal);
        if (stats >= 0)
            return text[..stats] + "mod-playbots" + text[(stats + "mod-stats".Length)..].TrimEnd('/');
        if (!Uri.TryCreate(text, UriKind.Absolute, out var uri))
            return null;
        return $"{uri.Scheme}://{uri.Authority}/v1/mod-playbots";
    }
}
