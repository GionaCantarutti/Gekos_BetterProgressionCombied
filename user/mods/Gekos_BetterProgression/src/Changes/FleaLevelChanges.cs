namespace GekosBetterProgression.Changes;

public static class FleaLevelChanges
{
    //Categories and items from this level on are never meant to be traded, the game uses 99
    private const int NEVER_UNLOCKS = 80;

    public static bool Apply(Context context)
    {
        var config = context.config.fleaMarketChanges;
        var ragfair = context.tables.Globals.Configuration.RagFair;

        //If SVM has its own level and wins, then the categories start from that one
        int level = context.svm?.Owns(ragfair) == true && context.svm.FleaLevelBefore != (int)ragfair.MinUserLevel ? (int)ragfair.MinUserLevel : config.unlockLevel;
        int shift = level - (context.svm?.FleaLevelBefore ?? (int)ragfair.MinUserLevel);
        ragfair.MinUserLevel = level;

        if (shift == 0 && config.categoriesUnlockLater) return true;

        int NewLevel(int level) => ShiftLevel(level, shift, config);

        foreach (var category in context.tables.Templates.Handbook.Categories)
        {
            if (category.RagfairLevelToTrade is not null) category.RagfairLevelToTrade = NewLevel((int)category.RagfairLevelToTrade);
        }

        foreach (var item in context.tables.Templates.Items.Values)
        {
            if (item.Properties?.RagfairLevelToTrade is not null) item.Properties.RagfairLevelToTrade = NewLevel((int)item.Properties.RagfairLevelToTrade);
        }

        return true;
    }

    public static int ShiftLevel(int level, int shift, GekoConfig.FleaMarketChanges config)
    {
        if (!CanUnlock(level)) return level;
        return config.categoriesUnlockLater ? Math.Clamp(level + shift, 0, NEVER_UNLOCKS - 1) : 0;
    }

    //Negative levels mean that it can't be traded either
    public static bool CanUnlock(int level) => level > 0 && level < NEVER_UNLOCKS;
}
