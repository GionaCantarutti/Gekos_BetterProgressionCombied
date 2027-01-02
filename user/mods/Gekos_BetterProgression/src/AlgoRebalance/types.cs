using SPTarkov.Server.Core.Models.Eft.Common.Tables;

namespace GekosBetterProgression.AlgoRebalance;

/// <summary>One of the reasons for a score. Subject is what it's about, if that's something that has a name: an item, a trader or a caliber</summary>
public record ScoreStep(string Reason, double Change, string Subject = "");

/// <summary>
/// The loyalty score of an offer, together with everything that contributed to it
/// </summary>
public class Score
{
    private readonly List<ScoreStep> steps = [];

    public IReadOnlyList<ScoreStep> Steps => steps;

    //Adding up decimals leaves tiny errors behind (0.1 + 0.2 isn't exactly 0.3), which would be enough to end up on the wrong side of a loyalty level
    public double Value => Math.Round(steps.Sum(step => step.Change), 4);

    //The first step is where the score starts from, so it's worth listing even if it's zero
    public void Add(string reason, double change, string subject = "")
    {
        if (change == 0 && steps.Count > 0) return;

        int known = steps.FindIndex(step => step.Reason == reason && step.Subject == subject);
        if (known >= 0) steps[known] = steps[known] with { Change = steps[known].Change + change };
        else steps.Add(new ScoreStep(reason, change, subject));
    }
}

/// <summary>How the loyalty level of an offer was decided. IsFixed is for levels set by hand, which skip the calculation</summary>
public record ScoredOffer(Score Score, bool IsFixed);

/// <summary>An offer that's about to get a new loyalty level</summary>
public class ChangedItem(Item trade, Score score, Trader trader, bool isWeapon = false, bool logChange = false)
{
    public readonly Item trade = trade;
    public readonly Score score = score;
    public readonly Trader trader = trader;
    public readonly bool isWeapon = isWeapon;
    public readonly bool logChange = logChange;

    //How much of the score comes from the way this specific offer is sold, see Core.AddOfferAdjustments
    public double offerAdjustment;
}

/// <summary>The offers that are about to change, by the loyalty level they're going to have</summary>
public class ChangesByLevel : Dictionary<int, List<ChangedItem>>
{
    public void Add(int level, ChangedItem change)
    {
        if (!TryGetValue(level, out var changes)) this[level] = changes = [];
        changes.Add(change);
    }

    public Dictionary<string, ChangedItem> ById() => Values.SelectMany(changes => changes).ToDictionary(change => (string)change.trade.Id);
}
