using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Utils;

namespace CS2PlayBots;

/// <summary>
/// The server stays on hard. These bots are marked expert.
/// Aim error is left alone so they do not turn into aimbots.
/// The short wake loop removes the freeze, lets a running bot shoot, and strafes them out of a corner.
/// </summary>
public static class PlayStyle
{
    private const int Expert = 3;
    private const float PushSeconds = 8f;
    private const float WakeSeconds = 1f;
    private const float CloseRange = 800f;
    private const float SeeDistance = 2000f;
    private const float RevengeSeconds = 2.5f;
    private const float CornerDegrees = 45f;
    private static readonly Vector From = new();
    private static readonly Vector To = new();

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

    /// <summary>
    /// Several times a second. Clears the flinch and the polite stop, and prefers a real enemy
    /// over another bot when that player is in view or just shot this bot.
    /// </summary>
    public static void Wake(IReadOnlyCollection<string> names, bool bombObjective)
    {
        if (names.Count == 0)
            return;

        var now = Server.CurrentTime;
        foreach (var player in Utilities.GetPlayers())
        {
            if (player is not { IsValid: true, PawnIsAlive: true })
                continue;
            if (!names.Contains(player.PlayerName))
                continue;

            var pawn = player.PlayerPawn.Value;
            if (pawn is not { IsValid: true })
                continue;
            var bot = pawn.Bot;
            if (bot is null)
                continue;

            Stop(bot.SurpriseTimer, now);
            Stop(bot.WaitTimer, now);
            Stop(bot.PoliteTimer, now);
            bot.IsWaitingBehindFriend = false;
            if (bot.IsEnemyVisible)
                bot.CurrentEnemyAcquireTimestamp = now - 0.05f;

            // A running bot keeps its feet moving and fires on the way through.
            // Counter-terrorists who are holding a site are not in this state.
            var running = Running(bot.HurryTimer, now) || Running(bot.MustRunTimer, now);
            if (running)
            {
                Start(bot.MustRunTimer, now, WakeSeconds);
                bot.IsStopping = false;
                if (bot.IsEnemyVisible)
                    bot.IsRapidFiring = true;
            }
            else if (!bot.IsAimingAtEnemy)
            {
                bot.IsStopping = false;
            }

            // Hurry means the bomb plan already sent this counter-terrorist. Leave the sprint alone.
            if (bombObjective && player.Team == CsTeam.CounterTerrorist && !Running(bot.HurryTimer, now))
            {
                Start(bot.SneakTimer, now, WakeSeconds);
                bot.CombatRange = CloseRange;
            }

            PreferHuman(bot, pawn, player.Team, names, now);
            if (running && bot.IsEnemyVisible && bot.IsAimingAtEnemy)
                bot.IsStopping = false;

            var strafe = CornerStrafe(bot);
            var attack = running && bot.IsEnemyVisible && bot.IsAimingAtEnemy;
            if (strafe != 0 || attack)
                Nudge(pawn, strafe, attack);
        }
    }

    /// <summary>
    /// Positive when the path bends left. Zero when the bot is not coming up on a corner.
    /// </summary>
    private static int CornerStrafe(CCSBot bot)
    {
        if (bot.IsOpeningDoor)
            return 0;
        var turn = Normalize(bot.LookAheadAngle - bot.ForwardAngle);
        if (MathF.Abs(turn) < CornerDegrees)
            return 0;
        return turn > 0f ? 1 : -1;
    }

    private static void Nudge(CCSPlayerPawn pawn, int strafe, bool attack)
    {
        var services = pawn.MovementServices;
        if (services == null)
            return;

        var states = services.Buttons.ButtonStates;
        var bits = states[0];
        if (strafe > 0)
        {
            bits |= (ulong)PlayerButtons.Moveleft;
            bits &= ~(ulong)PlayerButtons.Moveright;
            bits |= (ulong)PlayerButtons.Forward;
        }
        else if (strafe < 0)
        {
            bits |= (ulong)PlayerButtons.Moveright;
            bits &= ~(ulong)PlayerButtons.Moveleft;
            bits |= (ulong)PlayerButtons.Forward;
        }

        if (attack)
            bits |= (ulong)PlayerButtons.Attack;
        states[0] = bits;
    }

    private static float Normalize(float degrees)
    {
        degrees %= 360f;
        if (degrees > 180f)
            degrees -= 360f;
        if (degrees < -180f)
            degrees += 360f;
        return degrees;
    }

    private static void PreferHuman(CCSBot bot, CCSPlayerPawn pawn, CsTeam team, IReadOnlyCollection<string> names, float now)
    {
        var current = Controller(bot.Enemy.Value);
        if (current != null && IsRealHuman(current, names) && IsEnemy(current, team))
            return;

        var attackerPawn = bot.Attacker.Value;
        var attacker = Controller(attackerPawn);
        if (attackerPawn is { IsValid: true }
            && attacker != null
            && now - bot.AttackedTimestamp < RevengeSeconds
            && IsRealHuman(attacker, names)
            && IsEnemy(attacker, team))
        {
            LookAt(bot, attackerPawn, now, spotted: false);
            return;
        }

        CCSPlayerPawn? nearest = null;
        var nearestDistance = SeeDistance * SeeDistance;
        foreach (var other in Utilities.GetPlayers())
        {
            if (other is not { IsValid: true, PawnIsAlive: true })
                continue;
            if (!IsRealHuman(other, names) || !IsEnemy(other, team))
                continue;
            var otherPawn = other.PlayerPawn.Value;
            if (otherPawn is not { IsValid: true })
                continue;
            if (!Sees(pawn, otherPawn, ref nearestDistance))
                continue;
            nearest = otherPawn;
        }

        if (nearest != null)
            LookAt(bot, nearest, now, spotted: true);
    }

    private static void LookAt(CCSBot bot, CCSPlayerPawn target, float now, bool spotted)
    {
        bot.Enemy.Raw = target.EntityHandle.Raw;
        if (target.AbsOrigin is { } origin)
        {
            bot.LastEnemyPosition.X = origin.X;
            bot.LastEnemyPosition.Y = origin.Y;
            bot.LastEnemyPosition.Z = origin.Z + 40f;
        }

        if (!spotted)
            return;
        bot.IsEnemyVisible = true;
        bot.CurrentEnemyAcquireTimestamp = now - 0.05f;
    }

    private static bool Sees(CCSPlayerPawn from, CCSPlayerPawn target, ref float bestDistance)
    {
        Eye(from, From);
        Eye(target, To);
        var dx = From.X - To.X;
        var dy = From.Y - To.Y;
        var dz = From.Z - To.Z;
        var distance = (dx * dx) + (dy * dy) + (dz * dz);
        if (distance >= bestDistance)
            return false;

        try
        {
            var trace = Trace.TraceEndShape(From, To, from);
            if (trace.DidHit() && trace.Fraction < 0.9f)
                return false;
        }
        catch (Exception)
        {
            return false;
        }

        bestDistance = distance;
        return true;
    }

    private static void Eye(CCSPlayerPawn pawn, Vector into)
    {
        var origin = pawn.AbsOrigin;
        if (origin == null)
            return;
        var view = pawn.ViewOffset;
        into.X = origin.X + view.X;
        into.Y = origin.Y + view.Y;
        into.Z = origin.Z + (view.Z == 0f ? 64f : view.Z);
    }

    private static CCSPlayerController? Controller(CCSPlayerPawn? pawn)
    {
        if (pawn is not { IsValid: true })
            return null;
        var controller = pawn.OriginalController.Value;
        return controller is { IsValid: true } ? controller : null;
    }

    private static bool IsRealHuman(CCSPlayerController player, IReadOnlyCollection<string> names)
    {
        return player is { IsBot: false, IsHLTV: false } && !names.Contains(player.PlayerName);
    }

    private static bool IsEnemy(CCSPlayerController player, CsTeam team)
    {
        return player.Team is CsTeam.Terrorist or CsTeam.CounterTerrorist && player.Team != team;
    }

    private static bool Running(CountdownTimer timer, float now)
    {
        return timer.Duration > 0f && now - timer.Timestamp < timer.Duration;
    }

    private static void Hunt(CCSBot bot, float now)
    {
        bot.IsRogue = true;
        Start(bot.RogueTimer, now);
        Start(bot.HurryTimer, now);
        Start(bot.MustRunTimer, now);
    }

    private static void Start(CountdownTimer timer, float now, float seconds = PushSeconds)
    {
        timer.Duration = seconds;
        timer.Timestamp = now;
    }

    private static void Stop(CountdownTimer timer, float now)
    {
        timer.Duration = 0f;
        timer.Timestamp = now - 1f;
    }
}
