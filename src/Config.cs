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
    /// <summary>Scoreboard medal item id. 0 leaves the badge unset.</summary>
    [JsonPropertyName("Flair")] public uint Flair { get; set; }
    /// <summary>CS2 crosshair share code. Empty leaves the default bot crosshair.</summary>
    [JsonPropertyName("Crosshair")] public string Crosshair { get; set; } = "";
    /// <summary>Premier CS Rating shown on the scoreboard. 0 leaves the rank unset.</summary>
    [JsonPropertyName("Rank")] public int Rank { get; set; }
    /// <summary>Premier wins. The badge stays hidden below 10.</summary>
    [JsonPropertyName("Wins")] public int Wins { get; set; }
}

public sealed class PluginConfig : BasePluginConfig
{
    [JsonPropertyName("ConfigVersion")] public override int Version { get; set; } = 1;
    [JsonPropertyName("Enabled")] public bool Enabled { get; set; } = true;
    /// <summary>How many of the server's existing bots are disguised.</summary>
    [JsonPropertyName("Count")] public int Count { get; set; } = 5;
    /// <summary>Keep every disguised bot until more than this many real players are online. Each player after that replaces one.</summary>
    [JsonPropertyName("KeepUntil")] public int KeepUntil { get; set; } = 3;
    /// <summary>
    /// Follow the server bomb cvars. Terrorists rush the execute. Counter-terrorists hold sites.
    /// Off on aim, where those cvars have no sites to play.
    /// </summary>
    [JsonPropertyName("BombObjective")] public bool BombObjective { get; set; } = true;

    [JsonPropertyName("Profiles")]
    public List<PlaybotProfile> Profiles { get; set; } =
    [
        new() { Name = "d0nq", AccountId = 4100001001, Avatar = "rush.png", Flair = 874, Crosshair = "CSGO-xya95-7ArHk-OaLYL-jHXSG-YuOfN", Rank = 17640, Wins = 210 },
        new() { Name = "Zyv0o", AccountId = 4100001002, Avatar = "chicken.png", Flair = 996, Crosshair = "CSGO-HVFY3-Bbo9X-wPYmL-Csttj-cOATA", Rank = 14280, Wins = 96 },
        new() { Name = "m0nes", AccountId = 4100001003, Avatar = "bomb.png", Flair = 1001, Crosshair = "CSGO-84zfF-dFGSc-FZB5J-FPLvK-5tqEM", Rank = 11850, Wins = 64 },
        new() { Name = "sh1rq", AccountId = 4100001004, Avatar = "mask.png", Flair = 4354, Crosshair = "CSGO-94rmx-JzXAm-2TOeK-GeMcX-2DcUN", Rank = 9340, Wins = 41 },
        new() { Name = "fl4mz", AccountId = 4100001005, Avatar = "crosshair.png", Flair = 6034, Crosshair = "CSGO-HU9XY-zs5dA-5dReu-KVNjT-8yEJC", Rank = 15920, Wins = 155 },
    ];

    public void Normalize()
    {
        Count = Math.Clamp(Count, 1, 10);
        KeepUntil = Math.Clamp(KeepUntil, 0, 64);
        var seenNames = new HashSet<string>(StringComparer.Ordinal);
        var seenIds = new HashSet<uint>();
        Profiles = Profiles
            .Where(p => seenNames.Add(p.Name) && p.AccountId != 0 && seenIds.Add(p.AccountId))
            .Where(p => NamePattern.IsMatch(p.Name) && AvatarPattern.IsMatch(p.Avatar))
            .Take(Count)
            .ToList();
        foreach (var profile in Profiles)
        {
            profile.Crosshair ??= "";
            if (!CrosshairPattern.IsMatch(profile.Crosshair))
                profile.Crosshair = "";
            profile.Rank = Math.Clamp(profile.Rank, 0, 39999);
            profile.Wins = Math.Clamp(profile.Wins, 0, 9999);
            if (profile.Rank > 0 && profile.Wins < 10)
                profile.Wins = 10;
        }
        Count = Profiles.Count;
    }

    public static readonly Regex NamePattern = new("^[A-Za-z0-9._-]{2,24}$", RegexOptions.CultureInvariant);
    public static readonly Regex AvatarPattern = new("^[A-Za-z0-9._-]{1,32}\\.png$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);
    public static readonly Regex CrosshairPattern = new("^$|^CSGO(?:-[A-HJ-Za-km-z2-9]{5}){5}$", RegexOptions.CultureInvariant);
}
