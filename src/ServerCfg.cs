namespace CS2PlayBots;

/// <summary>
/// sp_server_id and sp_api_round_address are CounterStrikeSharp fake cvars
/// owned by CS2SP. ConVar.Find does not see them. The rendered server.cfg
/// already has the values before the server starts.
/// </summary>
public static class ServerCfg
{
    public static bool TryRead(string path, out string serverId, out string statsUrl)
    {
        serverId = "";
        statsUrl = "";
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            return false;

        foreach (var raw in File.ReadLines(path))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line.StartsWith("//", StringComparison.Ordinal))
                continue;
            if (Take(line, "sp_server_id", out var id))
                serverId = id;
            else if (Take(line, "sp_api_round_address", out var url))
                statsUrl = url;
        }

        return serverId.Length > 0 && statsUrl.Length > 0;
    }

    public static string? CfgPath(string? gameDirectory)
    {
        if (string.IsNullOrWhiteSpace(gameDirectory))
            return null;
        var dir = gameDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var csgo = Path.GetFileName(dir).Equals("csgo", StringComparison.OrdinalIgnoreCase)
            ? dir
            : Path.Combine(dir, "csgo");
        return Path.Combine(csgo, "cfg", "server.cfg");
    }

    private static bool Take(string line, string key, out string value)
    {
        value = "";
        if (!line.StartsWith(key, StringComparison.Ordinal))
            return false;
        if (line.Length == key.Length || !char.IsWhiteSpace(line[key.Length]))
            return false;

        var rest = line[(key.Length + 1)..].Trim();
        if (rest.Length >= 2 && rest[0] == '"')
        {
            var end = rest.IndexOf('"', 1);
            value = end > 1 ? rest[1..end] : "";
            return value.Length > 0;
        }

        var space = rest.IndexOfAny([' ', '\t']);
        value = space < 0 ? rest : rest[..space];
        return value.Length > 0;
    }
}
