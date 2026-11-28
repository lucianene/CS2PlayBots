using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Utils;

namespace CS2PlayBots;

/// <summary>
/// Casual bomb rules for the disguised bots only.
/// Terrorists keep the bomb and push it. Counter-terrorists hold until the bomb is seen, then all of them go.
/// </summary>
public static class BombPlan
{
    private const float SeeDistance = 1800f;
    private const float PickupDistance = 200f;
    private const float PushSeconds = 8f;

    public static void Apply(IReadOnlyCollection<string> names, float now)
    {
        try
        {
            var planted = FindPlanted();
            if (planted?.AbsOrigin is { } plantedAt)
            {
                planted.EntitySpottedState.Spotted = true;
                foreach (var player in Side(names, CsTeam.CounterTerrorist))
                    Send(player, plantedAt, now);
                return;
            }

            var bomb = FindCarried();
            if (bomb?.AbsOrigin is not { } bombAt)
                return;

            var terrorists = Side(names, CsTeam.Terrorist);
            var owner = Carrier(bomb);
            var livingOwner = owner is { IsValid: true, PawnIsAlive: true, Team: CsTeam.Terrorist } ? owner : null;
            var specialOwnsIt = livingOwner != null && names.Contains(livingOwner.PlayerName);
            var humanOwnsIt = livingOwner != null && !livingOwner.IsBot && !specialOwnsIt;

            if (humanOwnsIt)
            {
                foreach (var player in terrorists)
                    Send(player, bombAt, now);
            }
            else if (specialOwnsIt && bomb.StartedArming)
            {
                foreach (var player in terrorists)
                {
                    if (player == livingOwner)
                        continue;
                    Send(player, bombAt, now);
                }
            }
            else if (specialOwnsIt)
            {
                foreach (var player in terrorists)
                {
                    if (player == livingOwner)
                        continue;
                    Send(player, bombAt, now);
                }
            }
            else
            {
                foreach (var player in terrorists)
                    Send(player, bombAt, now);
                var nearest = Nearest(terrorists, bombAt);
                var origin = nearest?.PlayerPawn.Value?.AbsOrigin;
                if (nearest != null && origin != null && DistanceSquared(origin, bombAt) <= PickupDistance * PickupDistance)
                    nearest.GiveNamedItem("weapon_c4");
            }

            if (SeenBy(names, bomb, bombAt))
            {
                bomb.EntitySpottedState.Spotted = true;
                foreach (var player in Side(names, CsTeam.CounterTerrorist))
                    Send(player, bombAt, now);
            }
        }
        catch (Exception)
        {
            // A map change can leave the bomb entity half-destroyed for one tick.
        }
    }

    private static void Send(CCSPlayerController player, Vector target, float now)
    {
        var pawn = player.PlayerPawn.Value;
        var bot = pawn?.Bot;
        if (pawn is not { IsValid: true } || bot is null || pawn.AbsOrigin is not { } origin)
            return;

        bot.IsRogue = false;
        Copy(bot.GoalPosition, target);
        Copy(bot.NoisePosition, target);
        bot.NoiseTimestamp = now;
        bot.NoiseTravelDistance = MathF.Sqrt(DistanceSquared(origin, target));
        Start(bot.HurryTimer, now);
        Start(bot.MustRunTimer, now);
        Stop(bot.RepathTimer, now);
    }

    private static bool SeenBy(IReadOnlyCollection<string> names, CC4 bomb, Vector bombAt)
    {
        if (bomb.EntitySpottedState.Spotted)
            return true;

        var limit = SeeDistance * SeeDistance;
        foreach (var player in Side(names, CsTeam.CounterTerrorist))
        {
            var origin = player.PlayerPawn.Value?.AbsOrigin;
            if (origin != null && DistanceSquared(origin, bombAt) <= limit)
                return true;
        }

        return false;
    }

    private static List<CCSPlayerController> Side(IReadOnlyCollection<string> names, CsTeam team)
    {
        var list = new List<CCSPlayerController>();
        foreach (var player in Utilities.GetPlayers())
        {
            if (player is not { IsValid: true, PawnIsAlive: true })
                continue;
            if (player.Team != team || !names.Contains(player.PlayerName))
                continue;
            if (player.PlayerPawn.Value is not { IsValid: true })
                continue;
            list.Add(player);
        }

        return list;
    }

    private static CCSPlayerController? Nearest(List<CCSPlayerController> players, Vector target)
    {
        CCSPlayerController? best = null;
        var bestDistance = float.MaxValue;
        foreach (var player in players)
        {
            var origin = player.PlayerPawn.Value?.AbsOrigin;
            if (origin == null)
                continue;
            var distance = DistanceSquared(origin, target);
            if (distance >= bestDistance)
                continue;
            bestDistance = distance;
            best = player;
        }

        return best;
    }

    private static CCSPlayerController? Carrier(CC4 bomb)
    {
        var owner = bomb.OwnerEntity.Value;
        if (owner is not { IsValid: true } || owner.DesignerName != "player")
            return null;
        var controller = owner.As<CCSPlayerPawn>().OriginalController.Value;
        return controller is { IsValid: true } ? controller : null;
    }

    private static CC4? FindCarried()
    {
        foreach (var bomb in Utilities.FindAllEntitiesByDesignerName<CC4>("weapon_c4"))
        {
            if (bomb.IsValid && !bomb.BombPlanted)
                return bomb;
        }

        return null;
    }

    private static CPlantedC4? FindPlanted()
    {
        foreach (var bomb in Utilities.FindAllEntitiesByDesignerName<CPlantedC4>("planted_c4"))
        {
            if (bomb.IsValid && bomb.BombTicking && !bomb.BombDefused && !bomb.HasExploded)
                return bomb;
        }

        return null;
    }

    private static float DistanceSquared(Vector a, Vector b)
    {
        var dx = a.X - b.X;
        var dy = a.Y - b.Y;
        var dz = a.Z - b.Z;
        return (dx * dx) + (dy * dy) + (dz * dz);
    }

    private static void Copy(Vector destination, Vector source)
    {
        destination.X = source.X;
        destination.Y = source.Y;
        destination.Z = source.Z;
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
