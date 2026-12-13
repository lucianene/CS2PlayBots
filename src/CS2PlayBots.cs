using BotHiderApi;
using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Core.Attributes;
using CounterStrikeSharp.API.Core.Attributes.Registration;
using CounterStrikeSharp.API.Core.Capabilities;
using CounterStrikeSharp.API.Modules.Commands;
using CounterStrikeSharp.API.Modules.Timers;
using Microsoft.Extensions.Logging;

namespace CS2PlayBots;

[MinimumApiVersion(300)]
public sealed class CS2PlayBots : BasePlugin, IPluginConfig<PluginConfig>
{
    private static readonly PluginCapability<IBotHiderApi> BotHider = new("bothider:api");

    public override string ModuleName => "CS2PlayBots";
    public override string ModuleVersion => "1.2.4";
    public override string ModuleAuthor => "PlayCup";
    public override string ModuleDescription => "Disguises a few existing bots";

    public PluginConfig Config { get; set; } = new();

    private bool _showing;
    private bool _hooksWarned;
    private int _managed;

    public void OnConfigParsed(PluginConfig config)
    {
        config.Normalize();
        Config = config;
        if (config.Count == 0)
            Logger.LogWarning("[CS2PlayBots] No valid profiles. Disguise stays off.");
    }

    public override void Load(bool hotReload)
    {
        AddTimer(1.0f, Tick, TimerFlags.REPEAT);
        AddTimer(0.1f, WakeSpecials, TimerFlags.REPEAT);
    }

    [ConsoleCommand("css_playbots", "Show PlayBot status")]
    [CommandHelper(whoCanExecute: CommandUsage.SERVER_ONLY)]
    public void OnStatus(CCSPlayerController? player, CommandInfo info)
    {
        info.ReplyToCommand(
            $"[CS2PlayBots] enabled={Config.Enabled} showing={_showing} humans={CountHumans()} " +
            $"disguised={_managed} keepUntil={Config.KeepUntil} bombObjective={Config.BombObjective}");
    }

    private void Tick()
    {
        if (Config.Count == 0)
            return;

        if (!Config.Enabled)
        {
            if (_showing)
                BeginHide(Resolve());
            return;
        }

        var api = Resolve();
        if (api is null || !Disguise.HooksReady(api))
        {
            if (!_hooksWarned)
                Logger.LogWarning("[CS2PlayBots] BotHider is not ready. Disguise stays off.");
            _hooksWarned = true;
            return;
        }

        _hooksWarned = false;
        var names = Config.Profiles.Select(profile => profile.Name).ToHashSet(StringComparer.Ordinal);
        var managedSlots = api.GetManagedSlots().ToHashSet();
        var humans = CountHumans(names, managedSlots);
        var desired = RosterPlan.Desired(humans, Config.Count, Config.KeepUntil);
        if (desired > 0)
        {
            if (!_showing)
                BeginShow(api);
        }
        else if (_showing)
        {
            BeginHide(api);
        }

        _managed = Disguise.CountOurs(api, Config.Profiles);
        if (desired > 0 && _managed >= desired)
            api.SetNameSource(false);
        else if (_managed < desired)
        {
            api.SetIdentityMode(BotIdentityMode.Player);
            api.SetNameSource(true);
        }

        if (desired > 0 && _managed > desired)
            Disguise.ReleaseOne(api, Config.Profiles);
        else if (desired > 0 && _managed < desired)
            Disguise.AssignMissing(api, Config.Profiles, desired, _managed);

        _managed = Disguise.CountOurs(api, Config.Profiles);
        if (_showing || desired > 0)
        {
            Disguise.ApplyAvatars(api, Config.Profiles);
            Disguise.ApplyFlair(api, Config.Profiles);
            Disguise.ApplyCrosshairs(api, Config.Profiles);
            Scoreboard.Apply(Config.Profiles);
            TakeoverGuard.Block(names);
            PlayStyle.Push(names, Config.BombObjective);
        }
    }

    private void WakeSpecials()
    {
        if (!Config.Enabled || !_showing || Config.Count == 0)
            return;

        var names = Config.Profiles.Select(profile => profile.Name).ToHashSet(StringComparer.Ordinal);
        PlayStyle.Wake(names, Config.BombObjective);
    }

    private void BeginShow(IBotHiderApi api)
    {
        Disguise.Show(api);
        _showing = true;
        Logger.LogInformation("[CS2PlayBots] Showing {Count} disguised bots.", Config.Count);
    }

    private void BeginHide(IBotHiderApi? api)
    {
        if (api is not null)
            Disguise.Hide(api);
        _showing = false;
        Logger.LogInformation("[CS2PlayBots] Hiding disguised bots, one at a time.");
    }

    private static IBotHiderApi? Resolve()
    {
        try
        {
            return BotHider.Get();
        }
        catch (KeyNotFoundException)
        {
            return null;
        }
    }

    private int CountHumans()
    {
        var names = Config.Profiles.Select(profile => profile.Name).ToHashSet(StringComparer.Ordinal);
        var api = Resolve();
        var slots = api is null ? [] : api.GetManagedSlots().ToHashSet();
        return CountHumans(names, slots);
    }

    private static int CountHumans(HashSet<string> disguisedNames, HashSet<int> managedSlots) =>
        Utilities.GetPlayers().Count(player =>
            player is { IsValid: true, IsBot: false, IsHLTV: false } &&
            player.Connected == PlayerConnectedState.Connected &&
            !string.IsNullOrWhiteSpace(player.PlayerName) &&
            !disguisedNames.Contains(player.PlayerName) &&
            !managedSlots.Contains(player.Slot));
}
