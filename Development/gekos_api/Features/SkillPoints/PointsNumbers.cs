using EFT.UI;
using gekos_api.Features.Modifiers;
using gekos_api.Game;
using gekos_api.Game.Modifiers;
using gekos_api.Game.Skills;

namespace gekos_api.Features.SkillPoints
{
    //Small green numbers that show how many skill points there are to spend, on the tabs that lead to where they can be spent
    static class PointsNumbers
    {
        //The right end of the big tabs is slanted
        private const float BIG_TAB_EDGE = 32;
        private const float SMALL_TAB_EDGE = 12;

        private static bool enabled;

        public static void Enable()
        {
            CharacterScreenShownHook.Shown += _ => Refresh();
            SkillsScreenShownHook.Shown += Refresh;
            Hooks.Enable(new CharacterScreenShownHook());
            enabled = true;
        }

        //Also called every now and then while the character screen is open, that way it doesn't matter when exactly the game finishes setting it up
        public static void Refresh()
        {
            if (!enabled) return;
            InventoryScreen screen = CharacterScreenShownHook.Current;
            if (screen == null || !screen.isActiveAndEnabled) return;

            int points = Characters.InRaid ? 0 : SkillPointsState.AvailablePoints();
            screen.SkillsTab().ShowNumber(points, BIG_TAB_EDGE, false);

            SkillsAndMasteringScreen skills = screen._skillsAndMasteringScreen;
            if (skills == null) return;
            skills._skillsTab.ShowNumber(points, SMALL_TAB_EDGE, true);
            skills._seasonalPerksTab.ShowNumber(ModifierShop.HasOffers ? points : 0, SMALL_TAB_EDGE, true);
        }
    }
}
