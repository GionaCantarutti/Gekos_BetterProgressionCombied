namespace GekosBetterProgression.Changes;

public static class TraderStartRepChanges
{
    public static void Apply(Context context)
    {
        var config = context.config.overrideInitialStanding;

        foreach (var side in Utils.StartingSides(context))
        {
            var standing = side.Trader!.InitialStanding!;
            if (config.changeDefault)
            {
                standing["default"] = config.defaultOverride;
                foreach (var trader in context.tables.Traders.Keys) standing[trader] = config.defaultOverride;
            }
            foreach (var (trader, value) in config.individualOverrides) standing[trader] = value;
        }
    }
}
