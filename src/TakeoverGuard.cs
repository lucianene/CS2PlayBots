using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;

namespace CS2PlayBots;

/// <summary>
/// Casual lets a dead player take the bot they are watching.
/// Mark every disguised bot as already controlled, and hide the
/// "take control" prompt while a real player is spectating one.
/// </summary>
public static class TakeoverGuard
{
    public static void Block(IReadOnlyCollection<string> names)
    {
        if (names.Count == 0)
            return;

        var pawns = new HashSet<IntPtr>();
        foreach (var player in Utilities.GetPlayers())
        {
            if (player is not { IsValid: true })
                continue;
            if (!names.Contains(player.PlayerName))
                continue;
            player.HasBeenControlledByPlayerThisRound = true;
            var pawn = player.PlayerPawn.Value;
            if (pawn is { IsValid: true })
                pawns.Add(pawn.Handle);
        }

        if (pawns.Count == 0)
            return;

        foreach (var player in Utilities.GetPlayers())
        {
            if (player is not { IsValid: true, IsBot: false, IsHLTV: false })
                continue;
            var target = player.DesiredObserverTarget.Value;
            if (target is not { IsValid: true })
                continue;
            if (!pawns.Contains(target.Handle))
                continue;
            player.CanControlObservedBot = false;
        }
    }
}
