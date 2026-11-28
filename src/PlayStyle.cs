using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;

namespace CS2PlayBots;

/// <summary>
/// The server stays on hard. These bots are marked expert, ignore the pack, and keep rushing.
/// Aim spread is left alone so they do not turn into aimbots.
/// </summary>
public static class PlayStyle
{
    private const int Expert = 3;
    private const float PushSeconds = 8f;

    public static void Push(IReadOnlyCollection<string> names)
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

            bot.IsRogue = true;
            Start(bot.RogueTimer, now);
            Start(bot.HurryTimer, now);
            Start(bot.MustRunTimer, now);
        }
    }

    private static void Start(CountdownTimer timer, float now)
    {
        timer.Duration = PushSeconds;
        timer.Timestamp = now;
    }
}
