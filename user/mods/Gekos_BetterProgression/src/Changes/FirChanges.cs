using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Eft.Hideout;
using System.Text.RegularExpressions;
using SPTarkov.Server.Core.Models.Spt.Config;

namespace GekosBetterProgression.Changes;

public class FirChanges
{

    private static readonly Regex foundInRaidRegex = new Regex("Find.*in raid", RegexOptions.IgnoreCase);
    private static readonly Regex inRaidRegex = new Regex("in raid", RegexOptions.IgnoreCase);

    private static void RemoveInRaid(Dictionary<string, string> texts)
    {
        foreach (var key in texts.Keys.ToList())
        {
            string? text = texts[key];
            if (string.IsNullOrEmpty(text)) continue;

            if (foundInRaidRegex.IsMatch(text)) texts[key] = inRaidRegex.Replace(text, "");
        }
    }

    public static bool RemoveFirFromQuests(Context context)
    {

        foreach (Quest quest in context.tables.Templates.Quests.Values)
        {
            var sets = new List<List<QuestCondition>?> {
                quest.Conditions.AvailableForFinish,
                quest.Conditions.AvailableForStart,
                quest.Conditions.Fail,
                quest.Conditions.Started,
                quest.Conditions.Success
            };

            // Quests carry their own text, which the game prefers over the global locale
            if (quest.Localization is not null)
            {
                foreach (var texts in quest.Localization.Values) RemoveInRaid(texts);
            }

            foreach (var set in sets)
            {
                if (set == null)
                {
                    continue;
                }

                foreach (var condition in set)
                {
                    if (condition.ConditionType == "HandoverItem" || condition.ConditionType == "FindItem")
                    {
                        condition.OnlyFoundInRaid = false;
                    }
                }
            }
        }

        var locales = context.tables.Locales.Global;

        // Remove "in raid" from locale text
        // Locales are lazy loaded and their cache can be cleared at any time, so edits have to be registered as transformers
        foreach (var lang in locales.Values)
        {
            lang.AddTransformer(locale =>
            {
                if (locale is null) return locale;

                RemoveInRaid(locale);

                return locale;
            });
        }

        return true;
    }

    public static bool RemoveFirFromFlea(Context context)
    {
        context.tables.Globals.Configuration.RagFair.IsOnlyFoundInRaidAllowed = false;
        return true;
    }

    public static bool RemoveFirFromHideout(Context context)
    {
        List<HideoutArea> hideoutAreas = context.tables.Hideout.Areas;

        foreach (var area in hideoutAreas)
        {
            foreach (var stage in area.Stages.Values)
            {
                List<StageRequirement>? itemReq = stage.Requirements?.FindAll(item => item.Type == "Item");

                if (itemReq is null)
                {
                    context.logger.Error($"Something went wrong when fetching requirements for {area.Type}");
                    continue;
                }

                foreach (var req in itemReq)
                {
                    req.IsSpawnedInSession = false;
                }
            }
        }

        return true;
    }

    public static bool RemoveFirFromRepeatables(Context context)
    {
        var questConfig = context.questConfig;

        if (questConfig?.RepeatableQuests == null)
        {
            context.logger.Warning("Repeatable quest config not found, skipping FiR removal");
            return false;
        }

        foreach (var repeatable in questConfig.RepeatableQuests)
        {
            foreach (var completion in repeatable.QuestConfig.CompletionConfig)
            {
                completion.RequiredItemsAreFiR = false;
            }
        }

        return true;
    }
}