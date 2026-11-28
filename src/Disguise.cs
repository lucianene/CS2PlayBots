using BotHiderApi;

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

    /// <summary>Show the BOT tag again and stop handing profiles to newly spawned bots.</summary>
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

    public static void ApplyFlair(IBotHiderApi api, IReadOnlyList<PlaybotProfile> profiles)
    {
        var byName = profiles.ToDictionary(profile => profile.Name, StringComparer.Ordinal);
        foreach (var slot in api.GetManagedSlots())
        {
            if (!byName.TryGetValue(api.GetPersonaName(slot), out var profile))
                continue;
            if (profile.Flair == 0 || api.GetScoreboardFlair(slot) == profile.Flair)
                continue;
            api.SetScoreboardFlair(slot, profile.Flair);
        }
    }

    public static void ApplyCrosshairs(IBotHiderApi api, IReadOnlyList<PlaybotProfile> profiles)
    {
        var byName = profiles.ToDictionary(profile => profile.Name, StringComparer.Ordinal);
        foreach (var slot in api.GetManagedSlots())
        {
            if (!byName.TryGetValue(api.GetPersonaName(slot), out var profile))
                continue;
            if (profile.Crosshair.Length == 0)
                continue;
            if (api.GetCrosshairCode(slot) == profile.Crosshair)
                continue;
            api.SetCrosshairCode(slot, profile.Crosshair);
        }
    }

    /// <summary>
    /// Paint profiles onto bots that are already connected.
    /// bot_kick is not used: on this server it leaves stuck joins and can latch bot_quota at 0.
    /// </summary>
    public static void AssignMissing(IBotHiderApi api, IReadOnlyList<PlaybotProfile> profiles, int desired, int current)
    {
        if (current >= desired)
            return;

        var names = Names(profiles);
        RememberEngineNames(api, names);
        var used = new HashSet<string>(StringComparer.Ordinal);
        var free = new List<int>();
        foreach (var slot in api.GetManagedSlots())
        {
            var persona = api.GetPersonaName(slot);
            if (names.Contains(persona))
                used.Add(persona);
            else
                free.Add(slot);
        }

        var unused = profiles.Where(profile => !used.Contains(profile.Name)).ToList();
        var count = Math.Min(desired - current, Math.Min(unused.Count, free.Count));
        for (var i = 0; i < count; i++)
            Apply(api, free[i], unused[i]);
    }

    /// <summary>Drop one disguised bot back to a normal bot. One call, so extras leave one at a time.</summary>
    public static bool ReleaseOne(IBotHiderApi api, IReadOnlyList<PlaybotProfile> profiles)
    {
        var names = Names(profiles);
        RememberEngineNames(api, names);
        foreach (var slot in api.GetManagedSlots())
        {
            if (!names.Contains(api.GetPersonaName(slot)))
                continue;

            api.SetScoreboardFlair(slot, 0);
            api.SetCrosshairCode(slot, "0");
            api.SetBotAvatar(slot, "0");
            api.SetBotSteamId(slot, 0);
            api.SetPersonaName(slot, EngineName(slot, names));
            return true;
        }

        return false;
    }

    private static void Apply(IBotHiderApi api, int slot, PlaybotProfile profile)
    {
        api.SetBotSteamId(slot, SteamId64Base + profile.AccountId);
        api.SetPersonaName(slot, profile.Name);
        if (profile.Flair != 0)
            api.SetScoreboardFlair(slot, profile.Flair);
        if (profile.Avatar.Length > 0)
            api.SetBotAvatar(slot, profile.Avatar);
        if (profile.Crosshair.Length > 0)
            api.SetCrosshairCode(slot, profile.Crosshair);
    }

    private static void RememberEngineNames(IBotHiderApi api, HashSet<string> names)
    {
        foreach (var slot in api.GetManagedSlots())
        {
            var persona = api.GetPersonaName(slot);
            if (string.IsNullOrWhiteSpace(persona) || names.Contains(persona) || FallbackNames.Contains(persona))
                continue;
            _engineNames[slot] = persona;
        }
    }

    private static string EngineName(int slot, HashSet<string> names)
    {
        if (_engineNames.TryGetValue(slot, out var saved) && !names.Contains(saved))
            return saved;
        return FallbackNames[Math.Abs(slot) % FallbackNames.Length];
    }

    private static HashSet<string> Names(IReadOnlyList<PlaybotProfile> profiles) =>
        profiles.Select(profile => profile.Name).ToHashSet(StringComparer.Ordinal);

    private const ulong SteamId64Base = 76561197960265728UL;

    private static readonly Dictionary<int, string> _engineNames = new();

    private static readonly string[] FallbackNames =
    [
        "Kyle", "Eric", "Reed", "Hank", "Wayne", "Dave", "Seth", "Chad", "Brad", "Cory",
    ];
}
