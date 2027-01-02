using System.Reflection;
using SPTarkov.Reflection.Patching;
using SPTarkov.Server.Core.Controllers;
using SPTarkov.Server.Core.Extensions;
using SPTarkov.Server.Core.Helpers.Profile;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.Server.Core.Services.Commerce;

namespace GekosBetterProgression.Changes;

/// <summary>
/// Skill bonuses that the server works out by itself. Their multipliers go into the values that the server and the game both read, instead of being applied by the client,
/// so that what the game shows is also what the server does
/// </summary>
public static class ServerBonuses
{
    private const string REROLL = "CharismaDailyQuestsRerollDiscount";

    //Max is what makes the bonus reach 100% at the last level, past that the server would do the opposite
    private record Bonus(Func<SkillsSettings, double> Get, Action<SkillsSettings, double> Set, double Max = double.MaxValue);

    private static readonly Dictionary<string, Bonus> BONUSES = new()
    {
        //Also counts the elite level
        ["IntellectRepairPointsCostReduction"] = new(skills => skills.Intellect.RepairPointsCostReduction, (skills, value) => skills.Intellect.RepairPointsCostReduction = value, 1 / 51.0),
        ["CharismaInsuranceDiscount"] = new(skills => skills.Charisma.BonusSettings.LevelBonusSettings.InsuranceDiscount, (skills, value) => skills.Charisma.BonusSettings.LevelBonusSettings.InsuranceDiscount = value, 0.019),
        ["CharismaAdditionalDailyQuests"] = new(skills => skills.Charisma.BonusSettings.EliteBonusSettings.RepeatableQuestExtraCount, (skills, value) => skills.Charisma.BonusSettings.EliteBonusSettings.RepeatableQuestExtraCount = (int)Math.Round(value)),
        ["HideoutResourceConsumption"] = new(skills => skills.HideoutManagement.ConsumptionReductionPerLevel, (skills, value) => skills.HideoutManagement.ConsumptionReductionPerLevel = value, 2),
        ["CraftingSingleTimeReduce"] = new(skills => skills.Crafting.CraftTimeReductionPerLevel, (skills, value) => skills.Crafting.CraftTimeReductionPerLevel = value, 2),
        ["CraftingContinueTimeReduce"] = new(skills => skills.Crafting.ProductionTimeReductionPerLevel, (skills, value) => skills.Crafting.ProductionTimeReductionPerLevel = value, 2)
    };

    /// <summary>The multipliers that are left for the client</summary>
    public static Dictionary<string, double> ForClient(Dictionary<string, double> multipliers) => multipliers.Where(buff => !BONUSES.ContainsKey(buff.Key)).ToDictionary();

    public static void Apply(Context context)
    {
        var multipliers = context.config.skillChanges.customMultipliers.skillBuffMultipliers;
        var skills = context.tables.Globals.Configuration.SkillsSettings;

        foreach (var (name, bonus) in BONUSES)
        {
            if (multipliers.TryGetValue(name, out double multiplier)) bonus.Set(skills, Math.Clamp(bonus.Get(skills) * multiplier, 0, bonus.Max));
        }

        new RepairCostPatch().Enable();
        new WaterFilterPatch().Enable();

        //The server has this one written into its code, while the game already shows the multiplied one
        if (!multipliers.TryGetValue(REROLL, out double reroll) || reroll == 1) return;
        RerollPatch.Multiplier = reroll;
        new RerollPatch().Enable();
        new RerollDiscountPatch().Enable();
    }
}

//Upgrades of the hideout also make repairs cheaper. Together with the skill it could end up at nothing, or less
public class RepairCostPatch : AbstractPatch
{
    protected override MethodBase GetTargetMethod() => typeof(RepairService).GetMethod("GetKitDivisor", BindingFlags.Instance | BindingFlags.NonPublic)!;

    [PatchPostfix]
    static void Postfix(ref double __result) => __result = Math.Max(__result, 0.01);
}

public class WaterFilterPatch : AbstractPatch
{
    protected override MethodBase GetTargetMethod() => typeof(HideoutHelper).GetMethod("GetWaterFilterDrainRate", BindingFlags.Instance | BindingFlags.NonPublic)!;

    [PatchPostfix]
    static void Postfix(ref double __result) => __result = Math.Max(__result, 0);
}

public class RerollPatch : AbstractPatch
{
    public static double Multiplier = 1;

    [ThreadStatic] public static bool IsRunning;

    protected override MethodBase GetTargetMethod() => typeof(RepeatableQuestController).GetMethod(nameof(RepeatableQuestController.ChangeRepeatableQuest))!;

    [PatchPrefix]
    static void Prefix() => IsRunning = true;

    [PatchFinalizer]
    static void Finalizer() => IsRunning = false;
}

//0.1% cheaper for each level. The only thing the server looks up there is Charisma, so more levels make for a bigger discount
public class RerollDiscountPatch : AbstractPatch
{
    protected override MethodBase GetTargetMethod() => typeof(ProfileExtensions).GetMethod(nameof(ProfileExtensions.GetSkillFromProfile))!;

    [PatchPostfix]
    static void Postfix(SkillTypes skill, ref CommonSkill? __result)
    {
        if (!RerollPatch.IsRunning || skill != SkillTypes.Charisma || __result is null) return;
        double levels = Math.Min(50, Math.Floor(__result.Progress / 100)) * RerollPatch.Multiplier;
        __result = __result with { Progress = Math.Clamp(levels, 0, 1000) * 100 };
    }
}
