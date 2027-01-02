namespace GekosBetterProgression.Changes;

public static class AdditionalItemsChanges
{
    public static void Apply(Context context)
    {
        var buffs = context.tables.Globals.Configuration.Health.Effects.Stimulator.Buffs;
        foreach (var (id, buff) in context.advancedConfig.customBuffs) buffs[id] = buff;
        foreach (var (id, item) in context.advancedConfig.customItems) context.tables.Templates.Items[id] = item;
        foreach (var (id, texts) in context.advancedConfig.customLocales) Utils.AddToLocale(context, id, texts.Name, texts.ShortName, texts.Description);
    }
}
