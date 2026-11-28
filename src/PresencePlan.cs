namespace CS2PlayBots;

/// <summary>
/// Whether the disguised bots should be visible, and whether this tick is the
/// moment they have to leave. Between RestoreAt and KickAbove the previous
/// state stays, so one player joining and leaving does not flap the list.
/// </summary>
public readonly record struct PresenceDecision(bool ShowAsPlayers, bool KickNamed);

public static class PresencePlan
{
    public static PresenceDecision Decide(int humans, bool showing, int kickAbove, int restoreAt)
    {
        if (humans > kickAbove)
            return new PresenceDecision(false, showing);
        if (humans <= restoreAt)
            return new PresenceDecision(true, false);
        return new PresenceDecision(showing, false);
    }
}
