using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;

namespace CS2PlayBots;

/// <summary>
/// Premier rating on the scoreboard. The Steam profile card stays empty because these accounts are not real.
/// </summary>
public static class Scoreboard
{
    private const sbyte Premier = 11;

    public static void Apply(IReadOnlyList<PlaybotProfile> profiles)
    {
        var byName = profiles.ToDictionary(profile => profile.Name, StringComparer.Ordinal);
        foreach (var player in Utilities.GetPlayers())
        {
            if (player is not { IsValid: true })
                continue;
            if (!byName.TryGetValue(player.PlayerName, out var profile) || profile.Rank <= 0)
            {
                if (player.IsBot && player.CompetitiveRankType == Premier)
                    Clear(player);
                continue;
            }

            if (player.CompetitiveRankType != Premier)
                player.CompetitiveRankType = Premier;
            if (player.CompetitiveRanking != profile.Rank)
                player.CompetitiveRanking = profile.Rank;
            if (player.CompetitiveWins != profile.Wins)
                player.CompetitiveWins = profile.Wins;
            if (player.CompetitiveRankingPredicted_Win == 0)
                player.CompetitiveRankingPredicted_Win = 180;
            if (player.CompetitiveRankingPredicted_Loss == 0)
                player.CompetitiveRankingPredicted_Loss = -150;
            if (player.CompetitiveRankingPredicted_Tie == 0)
                player.CompetitiveRankingPredicted_Tie = 15;
        }
    }

    private static void Clear(CCSPlayerController player)
    {
        player.CompetitiveRankType = 0;
        player.CompetitiveRanking = 0;
        player.CompetitiveWins = 0;
    }
}
