using System;
using System.Collections.Generic;
using System.Linq;

namespace GekosBetterProgression.AlgoRebalance;

public static class Ranking
{
    //How many times each item gets shifted among a group that starts all together. The worst ones get 0, anything
    //better than one of those gets 1, anything better than one of these gets 2 and so on, same as the recursive weapon shifting.
    //"Better" can go in circles when several stats are compared, items that are part of the same circle share the same rank
    public static Dictionary<T, int> Rank<T>(IReadOnlyList<T> items, Func<T, T, bool> isBetter) where T : notnull
    {
        int count = items.Count;

        //worseThan[a, b] is true if a is better than b, either directly or through a chain of other items
        var worseThan = new bool[count, count];
        for (int a = 0; a < count; a++)
        {
            for (int b = 0; b < count; b++) worseThan[a, b] = a != b && isBetter(items[a], items[b]);
        }

        var direct = (bool[,])worseThan.Clone();

        for (int mid = 0; mid < count; mid++)
        {
            for (int a = 0; a < count; a++)
            {
                for (int b = 0; b < count; b++) worseThan[a, b] |= worseThan[a, mid] && worseThan[mid, b];
            }
        }

        bool SameCircle(int a, int b) => a == b || (worseThan[a, b] && worseThan[b, a]);

        var ranks = new int?[count];

        int RankOf(int item)
        {
            if (ranks[item] is { } known) return known;

            var circle = Enumerable.Range(0, count).Where(other => SameCircle(item, other)).ToList();
            int rank = 0;

            foreach (var member in circle)
            {
                for (int other = 0; other < count; other++)
                {
                    if (direct[member, other] && !SameCircle(item, other)) rank = Math.Max(rank, RankOf(other) + 1);
                }
            }

            foreach (var member in circle) ranks[member] = rank;
            return rank;
        }

        return Enumerable.Range(0, count).ToDictionary(i => items[i], RankOf);
    }
}
