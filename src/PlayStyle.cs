using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Utils;

namespace CS2PlayBots;

/// <summary>
/// The server stays on hard. These bots are marked expert.
/// Aim spread is left alone so they do not turn into aimbots.
/// </summary>
public static class PlayStyle
{
    private const int Expert = 3;
    private const float PushSeconds = 8f;

    public static void Push(IReadOnlyCollection<string> names, bool bombObjective)
    {
        if (names.Count == 0)
            return;

        var now = Server.CurrentTime;
        foreach (var player in Utilities.GetPlayers())
        {
            if (player is not { IsValid: true })
                continue;
            if (!names.Contains(player.PlayerName))
                continue;

            player.PawnBotDifficulty = Expert;

            var pawn = player.PlayerPawn.Value;
            if (pawn is not { IsValid: true })
                continue;
            var bot = pawn.Bot;
            if (bot is null)
                continue;

            if (!bombObjective)
            {
                Hunt(bot, now);
                continue;
            }

            // Rogue bots drop the bomb plan. Casual cvars (bot_allow_rogues 0,
            // bot_defer_to_human_goals 0, bot_defer_to_human_items 0) only work
            // while this stays off.
            bot.IsRogue = false;
            Stop(bot.RogueTimer, now);
            if (player.Team == CsTeam.Terrorist)
            {
                Start(bot.HurryTimer, now);
                Start(bot.MustRunTimer, now);
            }
            else
            {
                Stop(bot.HurryTimer, now);
                Stop(bot.MustRunTimer, now);
            }
        }

        if (bombObjective)
            BombPlan.Apply(names, now);
    }

    private static void Hunt(CCSBot bot, float now)
    {
        bot.IsRogue = true;
        Start(bot.RogueTimer, now);
        Start(bot.HurryTimer, now);
        Start(bot.MustRunTimer, now);
    }

    private static void Start(CountdownTimer timer, float now)
    {
        timer.Duration = PushSeconds;
        timer.Timestamp = now;
    }

    private static void Stop(CountdownTimer timer, float now)
    {
        timer.Duration = 0f;
        timer.Timestamp = now - 1f;
    }
}
