using EFT.InventoryLogic;
using EFT.UI;
using gekos_api.Features.Modifiers;
using gekos_api.Game;
using Il2CppSystem.Threading.Tasks;
using System;

namespace gekos_api.Features.SkillPoints
{
    //Items that give skill points. They're used with the option that unpacks crates, the server does the rest.
    //Also notices the points from achievements, which the server counts as well
    static class SkillCoins
    {
        private static Task use;
        private static int achievements;

        public static void Enable()
        {
            //It gives 0 while coins are turned off on the server
            ItemOptionsHook.CanUnpack += item => IsCoin(item, out int points) && points > 0 && !Characters.InRaid;
            UnpackOptionHook.Added += NameOption;
            UnpackHook.Started += (item, task) =>
            {
                if (IsCoin(item, out _)) use = task;
            };
            Hooks.Enable(new ItemOptionsHook(), new ItemMenuHook(), new UnpackOptionHook(), new UnpackHook());
        }

        private static bool IsCoin(Item item, out int points)
        {
            bool isCoin = CharacterModifiers.Info.coins.TryGetValue(item.TemplateId.ToString(), out points);
            points *= item.StackObjectsCount;
            return isCoin;
        }

        private static void NameOption(Item item, ContextMenuButton button)
        {
            if (IsCoin(item, out int points)) button._text.text = points == 1 ? "GAIN SKILL POINT" : $"GAIN {points} SKILL POINTS";
        }

        //Called every now and then
        public static void Refresh()
        {
            if (Characters.InRaid || PmcSkills.Current == null) return;

            bool used = use != null && use.IsCompleted;
            int earned = PmcSkills.Current.Profile.AchievementsData?.Count ?? 0;
            if (!used && earned == achievements) return;

            if (used) use = null;
            achievements = earned;
            SkillPointsState.ModifiersChanged();
            SkillPointButtons.UpdateAll();
            PointsNumbers.Refresh();
        }
    }
}
