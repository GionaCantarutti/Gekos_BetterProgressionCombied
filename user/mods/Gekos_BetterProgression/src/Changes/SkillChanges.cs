namespace GekosBetterProgression.Changes;

public class SkillChanges()
{
    public static void Apply(Context context)
    {
        var skillConfig = context.config.skillChanges;

        ServerBonuses.Apply(context);

        if (!skillConfig.changeFatigue) return;

        var eftConfig = context.tables.Globals.Configuration;
        eftConfig.SkillFreshEffectiveness = skillConfig.skillFreshEffectiveness;
        eftConfig.SkillFreshPoints = skillConfig.skillFreshPoints;
        eftConfig.SkillPointsBeforeFatigue = skillConfig.skillPointsBeforeFatigue;
        eftConfig.SkillMinEffectiveness = skillConfig.skillMinEffectiveness;
        
    }
}
