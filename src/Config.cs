using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using CounterStrikeSharp.API.Core;

namespace CS2PlayBots;

public sealed class PlaybotProfile
{
    [JsonPropertyName("Name")] public string Name { get; set; } = "";
    /// <summary>Steam account id (the bot_info.json key), not a SteamID64.</summary>
    [JsonPropertyName("AccountId")] public uint AccountId { get; set; }
    /// <summary>PNG file name in addons/avatars. 16 KiB or smaller.</summary>
    [JsonPropertyName("Avatar")] public string Avatar { get; set; } = "";
}

public sealed class PluginConfig : BasePluginConfig
{
    [JsonPropertyName("ConfigVersion")] public override int Version { get; set; } = 1;
    [JsonPropertyName("Enabled")] public bool Enabled { get; set; } = true;
    /// <summary>How many of the server's existing bots are disguised. Default 3, an uneven gap.</summary>
    [JsonPropertyName("Count")] public int Count { get; set; } = 3;
    /// <summary>Hide and kick the disguised bots once this many humans are online.</summary>
    [JsonPropertyName("KickAbove")] public int KickAbove { get; set; } = 4;
    /// <summary>Bring them back only at or below this many humans, so the list does not flap.</summary>
    [JsonPropertyName("RestoreAt")] public int RestoreAt { get; set; } = 2;

    [JsonPropertyName("Profiles")]
    public List<PlaybotProfile> Profiles { get; set; } =
    [
        new() { Name = "radu", AccountId = 4100001001, Avatar = "radu.png" },
        new() { Name = "mara", AccountId = 4100001002, Avatar = "mara.png" },
        new() { Name = "teo", AccountId = 4100001003, Avatar = "teo.png" },
    ];

    public void Normalize()
    {
        KickAbove = Math.Clamp(KickAbove, 1, 64);
        RestoreAt = Math.Clamp(RestoreAt, 0, KickAbove - 1);
        Count = Math.Clamp(Count, 1, 10);
        var seenNames = new HashSet<string>(StringComparer.Ordinal);
        var seenIds = new HashSet<uint>();
        Profiles = Profiles
            .Where(p => seenNames.Add(p.Name) && p.AccountId != 0 && seenIds.Add(p.AccountId))
            .Where(p => NamePattern.IsMatch(p.Name) && AvatarPattern.IsMatch(p.Avatar))
            .Take(Count)
            .ToList();
        Count = Profiles.Count;
    }

    public static readonly Regex NamePattern = new("^[A-Za-z0-9._-]{2,24}$", RegexOptions.CultureInvariant);
    public static readonly Regex AvatarPattern = new("^[A-Za-z0-9._-]{1,32}\\.png$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);
}
