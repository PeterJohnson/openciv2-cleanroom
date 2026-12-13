using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;

namespace OpenCiv2.Core;

public enum HistorianTopic { Wealth, Units, Knowledge, Happiness, Size }

public sealed record HistorianRank(int Rank, int Civilization);

/// <summary>P07 §5 retained values and local disclosure. Ranking precedes filtering.</summary>
public sealed record HistorianReport(OwnedList<HistorianRank> Ranks)
{
    public HistorianTopic Topic { get; init; }

    public static HistorianReport Prepare(GameState world, HistorianTopic topic = HistorianTopic.Wealth)
    {
        MapKnowledge.RequireLocal(world);
        var totals = new int[EntityLimits.Civilizations];
        if (topic is HistorianTopic.Size or HistorianTopic.Happiness)
        {
            foreach (ref readonly var city in world.Entities.Cities.Scanned)
            {
                if (!city.Token.Occupied || (uint)city.Owner.Value >= totals.Length)
                {
                    continue;
                }

                int mood = topic == HistorianTopic.Happiness ? unchecked((sbyte)city.Happy - (sbyte)city.Unhappy) : 0;
                totals[city.Owner.Value] += city.Size + mood;
            }
        }
        else
        {
            for (int c = 1; c < totals.Length; ++c)
            {
                totals[c] = topic switch
                {
                    HistorianTopic.Wealth => world.Civilizations[c].Gold,
                    HistorianTopic.Units => world.UnitTotals[c],
                    HistorianTopic.Knowledge => Enumerable.Range(0, 100).Count(a => CivilizationKnowledge.KnowsAdvance(world.Civilizations, c, a)),
                    _ => throw new ArgumentOutOfRangeException(nameof(topic))
                };
            }
        }

        List<HistorianRank> ranks = [];
        for (int rank = 1; rank <= 7; ++rank)
        {
            int best = 0, selected = -1;
            for (int c = 1; c < totals.Length; ++c)
            {
                if (world.Globals.CivsAlive.Contains(c) && best <= totals[c])
                { best = totals[c]; selected = c; }
            }
            if (selected < 0)
            {
                break;
            }

            totals[selected] = -1;
            int local = world.Multiplayer.LocalHuman;
            if (selected == local || world.Civilizations[local].Treaties[selected].Contact || world.Globals.Difficulty == Difficulty.Chieftain)
            {
                ranks.Add(new(rank, selected));
            }
        }
        return new(new OwnedList<HistorianRank>(ranks)) { Topic = topic };
    }
}
