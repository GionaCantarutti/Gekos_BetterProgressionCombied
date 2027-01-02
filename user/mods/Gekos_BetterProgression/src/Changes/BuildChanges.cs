namespace GekosBetterProgression.Changes;

public class BuildChanges
{

    public static bool Apply(Context context)
    {
        GekoConfig.HideoutBuildsChanges config = context.config.hideoutBuildsChanges;

        foreach (var area in context.tables.Hideout.Areas)
        {
            foreach (var stage in area.Stages.Values)
            {
                var nonCurrencyReq = stage.Requirements.FindAll((req) => !Utils.IsCurrency(req.TemplateId) && context.IsFirstChange(req));
                foreach (var requirement in nonCurrencyReq)
                {
                    if (requirement.Count != null && requirement.Count != 0)
                    {
                        requirement.Count = ScaleCount(requirement.Count.Value, config);
                    }
                }
            }
        }

        return true;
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
