namespace CS2PlayBots;

/// <summary>
/// How many disguised bots should be on the server.
/// They all stay while real humans are at or below <paramref name="keepUntil"/>.
/// Each human after that replaces one disguised bot. The rest stay.
/// </summary>
public static class RosterPlan
{
    public static int Desired(int humans, int count, int keepUntil)
    {
        if (count <= 0)
            return 0;
        if (humans <= keepUntil)
            return count;
        var extra = humans - keepUntil;
        return Math.Max(0, count - extra);
    }
}
