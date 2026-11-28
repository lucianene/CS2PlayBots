using BotHiderApi;
using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;

namespace CS2PlayBots;

public static class Disguise
{
    public static bool HooksReady(IBotHiderApi api)
    {
        var signatures = api.GetSignatures();
        return signatures.Length > 0 && signatures.All(signature => signature.Addr != 0);
    }

    public static void Show(IBotHiderApi api)
    {
        api.SetNameSource(true);
        api.SetIdentityMode(BotIdentityMode.Player);
    }

    /// <summary>
    /// Bot identity first, then stop handing the profiles to newly spawned bots.
    /// Fill mode replaces a kick immediately; without the name-source change the
    /// replacement would pick up the same profile.
    /// </summary>
    public static void Hide(IBotHiderApi api)
    {
        api.SetIdentityMode(BotIdentityMode.Bot);
        api.SetNameSource(false);
    }

    public static int CountOurs(IBotHiderApi api, IReadOnlyList<PlaybotProfile> profiles)
    {
        var names = Names(profiles);
        var count = 0;
        foreach (var slot in api.GetManagedSlots())
        {
            if (names.Contains(api.GetPersonaName(slot)))
                count++;
        }
        return count;
    }

    public static void ApplyAvatars(IBotHiderApi api, IReadOnlyList<PlaybotProfile> profiles)
    {
        var byName = profiles.ToDictionary(profile => profile.Name, StringComparer.Ordinal);
        foreach (var slot in api.GetManagedSlots())
        {
            if (api.HasBotAvatar(slot))
                continue;
            if (!byName.TryGetValue(api.GetPersonaName(slot), out var profile))
                continue;
            api.SetBotAvatar(slot, profile.Avatar);
        }
    }

    /// <summary>Kick one disguised bot. Returns false when none of the profile names are connected.</summary>
    public static bool KickOne(IReadOnlyList<PlaybotProfile> profiles)
    {
        var names = Names(profiles);
        foreach (var player in Utilities.GetPlayers())
        {
            if (player is not { IsValid: true, IsBot: true })
                continue;
            if (!names.Contains(player.PlayerName))
                continue;
            Server.ExecuteCommand($"bot_kick \"{player.PlayerName}\"");
            return true;
        }
        return false;
    }

    private static HashSet<string> Names(IReadOnlyList<PlaybotProfile> profiles) =>
        profiles.Select(profile => profile.Name).ToHashSet(StringComparer.Ordinal);
}
