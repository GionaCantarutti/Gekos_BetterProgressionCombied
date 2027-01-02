using System.Text.RegularExpressions;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;

namespace GekosBetterProgression.Changes;

/// <summary>
/// Decides where items have to be found in raid
/// </summary>
public class FirChanges
{
    //The game writes it as "Find X in raid", "Find in raid: X" or "Hand over the found in raid X". Only the English texts are changed
    private static readonly Regex foundInRaidRegex = new(@"\s*\bfound in raid\b|(?<=\bfind\b.*)\s+in raid\b", RegexOptions.IgnoreCase);

    //Some objectives also have a hint about it
    private static readonly Regex hintRegex = new(@"\bmust have (?=the found in raid mark\b)", RegexOptions.IgnoreCase);

    private static void RemoveInRaid(Dictionary<string, string> texts, IEnumerable<string> keys)
    {
        foreach (string key in keys)
        {
            if (!texts.TryGetValue(key, out string? text) || string.IsNullOrEmpty(text)) continue;
            texts[key] = hintRegex.IsMatch(text) ? hintRegex.Replace(text, "don't need ") : foundInRaidRegex.Replace(text, "").TrimStart();
        }
    }

    public static bool ApplyToQuests(Context context)
    {
        var rules = context.config.misc.foundInRaid;
        var notRequired = new HashSet<string>();

        foreach (Quest quest in context.tables.Templates.Quests.Values)
        {
            FirRule rule = quest.IsStoryQuest == true ? rules.storyChapters : rules.quests;
            if (rule == FirRule.leaveAsIs || !context.IsFirstChange(quest)) continue;

            var conditions = new[]
            {
                quest.Conditions.AvailableForFinish,
                quest.Conditions.AvailableForStart,
                quest.Conditions.Fail,
                quest.Conditions.Started,
                quest.Conditions.Success
            }
                .SelectMany(set => set ?? [])
                .Where(condition => condition.ConditionType is "HandoverItem" or "FindItem").ToList();

            foreach (var condition in conditions)
            {
                if (rule == FirRule.notRequired) condition.OnlyFoundInRaid = false;
                else if (!IsMoney(condition)) condition.OnlyFoundInRaid = true;
            }

            if (rule != FirRule.notRequired) continue;

            var ids = conditions.Select(condition => condition.Id.ToString()).ToHashSet();
            notRequired.UnionWith(ids);

            // Quests carry their own text, which the game prefers over the global locale
            if (quest.Localization is null) continue;
            //Some of the texts belong to conditions that don't exist anymore. The keys with a space in them are the longer texts, such as what the trader says
            foreach (var texts in quest.Localization.Values) RemoveInRaid(texts, texts.Keys.Where(key => !key.Contains(' ')).ToList());
        }

        if (notRequired.Count == 0) return true;

        // Locales are lazy loaded and their cache can be cleared at any time, so edits have to be registered as transformers
        foreach (var lang in context.tables.Locales.Global.Values)
        {
            lang.AddTransformer(locale =>
            {
                if (locale is not null) RemoveInRaid(locale, notRequired);
                return locale;
            });
        }

        return true;
    }

    private static bool IsMoney(QuestCondition condition)
    {
        var target = condition.Target;
        return target is not null && (target.IsList ? target.List ?? [] : [target.Item ?? ""]).Any(item => Utils.Currencies.Contains(item));
    }

    public static bool ApplyToFlea(Context context)
    {
        FirRule rule = context.config.misc.foundInRaid.flea;
        if (rule != FirRule.leaveAsIs) context.tables.Globals.Configuration.RagFair.IsOnlyFoundInRaidAllowed = rule == FirRule.required;
        return true;
    }

    public static bool ApplyToHideout(Context context)
    {
        FirRule rule = context.config.misc.foundInRaid.hideout;
        if (rule == FirRule.leaveAsIs) return true;

        foreach (var area in context.tables.Hideout.Areas)
        {
            foreach (var stage in area.Stages.Values)
            {
                if (!context.IsFirstChange(stage)) continue;
                foreach (var requirement in stage.Requirements ?? [])
                {
                    if (requirement.Type == "Item" && !Utils.IsCurrency(requirement.TemplateId)) requirement.IsSpawnedInSession = rule == FirRule.required;
                }
            }
        }

        return true;
    }

    public static bool ApplyToRepeatables(Context context)
    {
        FirRule rule = context.config.misc.foundInRaid.dailyAndWeeklyTasks;
        if (rule == FirRule.leaveAsIs) return true;

        foreach (var repeatable in context.questConfig.RepeatableQuests)
        {
            foreach (var completion in repeatable.QuestConfig.CompletionConfig) completion.RequiredItemsAreFiR = rule == FirRule.required;
        }

        return true;
    }
}
