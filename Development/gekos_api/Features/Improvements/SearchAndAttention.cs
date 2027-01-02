using EFT;
using gekos_api.Game;
using gekos_api.Game.Skills;
using gekos_api.Helpers;

namespace gekos_api.Features.Improvements
{
    //In the base game both only make items appear faster, and Search just does it for bodies
    static class SearchAndAttention
    {
        private static bool separateRoles;

        public static void Enable(SearchConfig config)
        {
            separateRoles = config.separateRoles;
            if (!separateRoles && !config.searchAffectsContainers) return;

            SearchHook.Pace = Pace;
            Hooks.Enable(new SearchHook());
            Plugin.Instance.AddComponent<Searches>();
            //The game stops showing how much faster Search is at elite level, even though it still is
            SkillsCreatedHook.Created += skills => skills.SearchBuffSpeed.BuffType = SkillManager.EBuffType.Simple;

            if (separateRoles && config.instantItemChancePerLevel > 0)
            {
                SkillImprovements.Add(skills => skills.Attention, EBuffId.AttentionLootSpeed, SkillImprovements.INSTANT_ITEMS,
                    _ => AddedSkills.NewBonus(SkillImprovements.INSTANT_ITEMS, SkillImprovements.Percent(config.instantItemChancePerLevel)));
            }
        }

        private static SearchPace? Pace(SkillManager skills)
        {
            if (!PlayerSkills.Owns(skills.Search)) return null;

            float search = 1f + skills.SearchBuffSpeed.Value, attention = skills.AttentionLootSpeed.Value;
            if (!separateRoles) return new SearchPace { OpeningSpeed = 1f, ItemSpeed = search + attention };
            return new SearchPace { OpeningSpeed = 1f + attention, ItemSpeed = search, InstantItemChance = skills.Attention.BonusValue(SkillImprovements.INSTANT_ITEMS) };
        }
    }
}
