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

public class ChangedItem
{
    public Item trade;
    public Score score;
    public Trader trader;
    public bool logChange;
    public bool isWeapon;

    //How much of the score comes from the way this specific offer is sold, see Core.AddOfferAdjustments
    public double offerAdjustment;
    
    public ChangedItem(Item _trade, Score _score, Trader _trader, bool _logChange, bool _isWeapon)
    {
        this.trade = _trade;
        this.score = _score;
        this.trader = _trader;
        this.logChange = _logChange;
        this.isWeapon = _isWeapon;
    }
}
