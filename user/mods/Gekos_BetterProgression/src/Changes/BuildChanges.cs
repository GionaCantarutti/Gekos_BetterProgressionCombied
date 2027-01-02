namespace GekosBetterProgression.Changes;

public class BuildChanges
{

    public static void Apply(Context context)
    {
        var requirements = context.tables.Hideout.Areas.SelectMany(area => area.Stages!.Values).SelectMany(stage => stage.Requirements ?? [])
            .Where(needed => !Utils.IsCurrency(needed.TemplateId) && context.IsFirstChange(needed));

        foreach (var needed in requirements)
        {
            if (needed.Count is { } count and not 0) needed.Count = ScaleCount(count, context.config.hideoutBuildsChanges);
        }
    }

    //Only the amount that goes past the threshold is multiplied
    public static int ScaleCount(int count, GekoConfig.HideoutBuildsChanges config)
    {
        float newCount = count - config.threshold;
        if (newCount > 0) newCount *= (float)config.factor;
        newCount += config.threshold;

        return (int)(config.roundDown ? Math.Floor(newCount) : Math.Ceiling(newCount));
    }

}
