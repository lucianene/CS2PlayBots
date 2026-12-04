using BotHiderApi;
using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Core.Attributes;
using CounterStrikeSharp.API.Core.Attributes.Registration;
using CounterStrikeSharp.API.Core.Capabilities;
using CounterStrikeSharp.API.Modules.Commands;
using CounterStrikeSharp.API.Modules.Cvars;
using CounterStrikeSharp.API.Modules.Timers;
using Microsoft.Extensions.Logging;

namespace CS2PlayBots;

[MinimumApiVersion(300)]
public sealed class CS2PlayBots : BasePlugin, IPluginConfig<PluginConfig>
{
    private static readonly PluginCapability<IBotHiderApi> BotHider = new("bothider:api");

    public override string ModuleName => "CS2PlayBots";
    public override string ModuleVersion => "1.2.1";
    public override string ModuleAuthor => "PlayCup";
    public override string ModuleDescription => "Disguises a few existing bots and counts them on the PlayCup server list";

    public PluginConfig Config { get; set; } = new();

    private readonly Reporter _reporter = new();
    private bool _showing;
    private bool _hooksWarned;
    private bool _endpointWarned;
    private string? _reportUrl;
    private string _reportServerId = "";
    private int _lastPosted = -1;
    private DateTime _lastPostUtc = DateTime.MinValue;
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

    public override void Unload(bool hotReload)
    {
        _reporter.Dispose();
    }

    [ConsoleCommand("css_playbots", "Show PlayBot status")]
    [CommandHelper(whoCanExecute: CommandUsage.SERVER_ONLY)]
    public void OnStatus(CCSPlayerController? player, CommandInfo info)
    {
        info.ReplyToCommand(
            $"[CS2PlayBots] enabled={Config.Enabled} showing={_showing} humans={CountHumans()} " +
            $"disguised={_managed} posted={(_lastPosted < 0 ? "never" : _lastPosted.ToString())} " +
            $"keepUntil={Config.KeepUntil} bombObjective={Config.BombObjective}");
    }

    private void Tick()
    {
        if (Config.Count == 0)
        {
            Report(0);
            return;
        }

        if (!Config.Enabled)
        {
            if (_showing)
                BeginHide(Resolve());
            Report(0);
            return;
        }

        var api = Resolve();
        if (api is null || !Disguise.HooksReady(api))
        {
            if (!_hooksWarned)
            {
                Logger.LogWarning("[CS2PlayBots] BotHider is not ready. The site count stays at real players.");
                _hooksWarned = true;
            }
            Report(0);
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

        Report(_showing || desired > 0 ? Math.Min(_managed, Config.Count) : 0);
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

    private void Report(int count)
    {
        var due = count != _lastPosted || (DateTime.UtcNow - _lastPostUtc).TotalSeconds >= 20;
        if (!due)
            return;

        if (_reportUrl is null)
        {
            if (!TryEndpoint(out var url, out var serverId))
            {
                if (!_endpointWarned)
                {
                    Logger.LogWarning("[CS2PlayBots] sp_api_round_address or sp_server_id is empty. The site count is not updated.");
                    _endpointWarned = true;
                }
                return;
            }

            _reportUrl = url;
            _reportServerId = serverId;
            _endpointWarned = false;
        }

        var urlToPost = _reportUrl;
        var serverToPost = _reportServerId;
        _lastPostUtc = DateTime.UtcNow;
        _reporter.Post(urlToPost, serverToPost, count, ok =>
        {
            if (ok)
                _lastPosted = count;
            else
                _lastPostUtc = DateTime.MinValue;
        });
    }

    private static bool TryEndpoint(out string url, out string serverId)
    {
        url = "";
        serverId = "";

        var fromCvarUrl = PlaybotEndpoint.FromStatsUrl(Cvar("sp_api_round_address"));
        var fromCvarId = PlaybotEndpoint.Clean(Cvar("sp_server_id"));
        if (fromCvarUrl is not null && fromCvarId.Length > 0)
        {
            url = fromCvarUrl;
            serverId = fromCvarId;
            return true;
        }

        var path = ServerCfg.CfgPath(Server.GameDirectory);
        if (path is null || !ServerCfg.TryRead(path, out var fileId, out var fileUrl))
            return false;

        var resolved = PlaybotEndpoint.FromStatsUrl(fileUrl);
        var id = PlaybotEndpoint.Clean(fileId);
        if (resolved is null || id.Length == 0)
            return false;

        url = resolved;
        serverId = id;
        return true;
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

    private static string Cvar(string name)
    {
        try
        {
            return ConVar.Find(name)?.StringValue ?? "";
        }
        catch
        {
            return "";
        }
    }
}
