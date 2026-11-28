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
    public override string ModuleVersion => "1.0.0";
    public override string ModuleAuthor => "PlayCup";
    public override string ModuleDescription => "Disguises a few existing bots and counts them on the PlayCup server list";

    public PluginConfig Config { get; set; } = new();

    private readonly Reporter _reporter = new();
    private bool _showing;
    private int _kickTicks;
    private bool _hooksWarned;
    private bool _endpointWarned;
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
            $"kickAbove={Config.KickAbove} restoreAt={Config.RestoreAt}");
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
        var decision = PresencePlan.Decide(CountHumans(), _showing, Config.KickAbove, Config.RestoreAt);
        if (decision.ShowAsPlayers && !_showing)
            BeginShow(api);
        else if (!decision.ShowAsPlayers && _showing)
            BeginHide(api);

        if (_kickTicks > 0)
        {
            if (!Disguise.KickOne(Config.Profiles))
                _kickTicks = 0;
            else
                _kickTicks--;
        }

        _managed = _showing ? Disguise.CountOurs(api, Config.Profiles) : 0;
        if (_showing)
            Disguise.ApplyAvatars(api, Config.Profiles);

        Report(_showing ? Math.Min(_managed, Config.Count) : 0);
    }

    private void BeginShow(IBotHiderApi api)
    {
        Disguise.Show(api);
        _showing = true;
        _kickTicks = 0;
        Logger.LogInformation("[CS2PlayBots] Showing {Count} disguised bots.", Config.Count);
    }

    private void BeginHide(IBotHiderApi? api)
    {
        if (api is not null)
            Disguise.Hide(api);
        _showing = false;
        _kickTicks = 8;
        Logger.LogInformation("[CS2PlayBots] Hiding disguised bots.");
    }

    private void Report(int count)
    {
        var due = count != _lastPosted || (DateTime.UtcNow - _lastPostUtc).TotalSeconds >= 20;
        if (!due)
            return;

        var url = PlaybotEndpoint.FromStatsUrl(Cvar("sp_api_round_address"));
        var serverId = PlaybotEndpoint.Clean(Cvar("sp_server_id"));
        if (url is null || serverId.Length == 0)
        {
            if (!_endpointWarned)
            {
                Logger.LogWarning("[CS2PlayBots] sp_api_round_address or sp_server_id is empty. The site count is not updated.");
                _endpointWarned = true;
            }
            return;
        }

        _endpointWarned = false;
        _lastPostUtc = DateTime.UtcNow;
        _reporter.Post(url, serverId, count, ok =>
        {
            if (ok)
                _lastPosted = count;
            else
                _lastPostUtc = DateTime.MinValue;
        });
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

    private static int CountHumans() => Utilities.GetPlayers().Count(player =>
        player is { IsValid: true, IsBot: false, IsHLTV: false } &&
        player.Connected is PlayerConnectedState.Connected or PlayerConnectedState.Connecting);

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
