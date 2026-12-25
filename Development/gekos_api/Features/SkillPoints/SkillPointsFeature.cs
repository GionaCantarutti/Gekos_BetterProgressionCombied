using EFT;
using gekos_api.Game;
using gekos_api.Game.Skills;
using gekos_api.Logic;

namespace gekos_api.Features.SkillPoints
{
    //Points that are earned with the levels of the PMC and can be spent on any skill
    static class SkillPointsFeature
    {
        public static void Enable()
        {
            LevelReadHook.LevelRead += AddAllocatedPoints;
            SkillIconShownHook.Shown += SkillPointButtonsFactory.AddTo;
            SkillIconRedrawnHook.Redrawn += SkillPointButtons.RedrawXpOf;
            SkillsScreenShownHook.Shown += AvailablePointsLabel.Show;

            Hooks.Enable(new SkillIconShownHook(), new SkillIconRedrawnHook(), new SkillsScreenShownHook());
        }

        private static void AddAllocatedPoints(Skill skill, ref int level)
        {
            float allocated = SkillPointsState.Allocated(skill.Id);
            if (allocated <= 0 || !SkillPointsState.IsOwned(skill)) return;

            level = SkillMath.EffectiveLevel(level, allocated);
        }
    }
}
