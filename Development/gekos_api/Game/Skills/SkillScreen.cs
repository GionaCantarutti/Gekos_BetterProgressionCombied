using EFT;
using EFT.UI;
using HarmonyLib;
using SPTushonka.Reflection.Patching;
using System;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEngine;

namespace gekos_api.Game.Skills
{
    //An icon of the skills screen has been given a skill to show. Icons get reused for different skills
    class SkillIconShownHook : ModulePatch
    {
        public static event Action<SkillIcon, Skill> Shown;

        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(SkillIcon), nameof(SkillIcon.Show));
        }

        [PatchPostfix]
        private static void Postfix(SkillIcon __instance, Skill skill)
        {
            //The game stops filling the skills list if showing one of the icons throws
            try
            {
                Shown?.Invoke(__instance, skill);
            }
            catch (Exception e)
            {
                Hooks.Failed("add the skill point buttons", e);
            }
        }
    }

    //Setting the level is the last thing an icon does when its skill changes, right after writing the XP text
    class SkillIconRedrawnHook : ModulePatch
    {
        //Gets a pointer to the level panel of the icon
        public static event Action<IntPtr> Redrawn;

        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(SkillLevelPanel), nameof(SkillLevelPanel.SetLevel));
        }

        [PatchPostfix]
        private static void Postfix(SkillLevelPanel __instance)
        {
            try
            {
                Redrawn?.Invoke(__instance.Pointer);
            }
            catch (Exception e)
            {
                Hooks.Failed("update the XP of a skill icon", e);
            }
        }
    }

    class SkillsScreenShownHook : ModulePatch
    {
        public static event Action Shown;

        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(SkillsAndMasteringScreen), nameof(SkillsAndMasteringScreen.Show));
        }

        [PatchPostfix]
        private static void Postfix()
        {
            try
            {
                Shown?.Invoke();
            }
            catch (Exception e)
            {
                Hooks.Failed("show the available skill points", e);
            }
        }
    }

    //The character screen, which the skills screen is one of the tabs of
    class CharacterScreenShownHook : ModulePatch
    {
        public static event Action<InventoryScreen> Shown;

        public static InventoryScreen Current { get; private set; }

        protected override MethodBase GetTargetMethod()
        {
            //The other Show only passes everything on to this one
            return typeof(InventoryScreen).GetMethods().Single(method => method.Name == nameof(InventoryScreen.Show) && method.GetParameters().Length > 1);
        }

        [PatchPostfix]
        private static void Postfix(InventoryScreen __instance)
        {
            try
            {
                Current = __instance;
                Shown?.Invoke(__instance);
            }
            catch (Exception e)
            {
                Hooks.Failed("show the number of skill points", e);
            }
        }
    }

    static class SkillScreenExtensions
    {
        //Null while the screen is still being set up
        public static Tab SkillsTab(this InventoryScreen screen)
        {
            var tabs = screen._tabDictionary;
            return tabs != null && tabs.TryGetValue(EInventoryTab.Skills, out Tab tab) ? tab : null;
        }

        //The detailed view nests the icon in a child object, the grid view doesn't
        public static Transform IconArea(this SkillIcon icon)
        {
            Transform nested = icon.transform.Find("Skill Icon");
            return nested != null ? nested : icon.transform;
        }

        public static bool HasLevelPanel(this SkillIcon icon, IntPtr panel) => icon._levelPanel?.Pointer == panel;

        //Null if there's no text to copy the style of
        public static TextMeshProUGUI LevelText(this SkillIcon icon) => icon._levelPanel != null ? icon._levelPanel._level : null;

        public static void RedrawLevel(this SkillIcon icon, Skill skill)
        {
            //The detailed list view also has a panel next to the icon
            SkillPanel panel = icon.GetComponent<SkillPanel>();
            if (panel != null) panel.OnSkillLevelChanged();

            if (icon._levelPanel != null) icon._levelPanel.SetLevel(skill);
        }

        //The icon's own code has a copy of LevelExp in it that goes by the total level, but XP needs the native one
        public static void RedrawXp(this SkillIcon icon, Skill skill)
        {
            if (icon._progress == null) return;

            float progress = (float)Math.Round(skill.LevelProgress * skill.LevelExp, 2);
            icon._progress.text = skill.IsEliteLevel
                ? "<color=#c5c3b2>" + "maxed".Localized() + "</color>"
                : $"<color=#c5c3b2><b>{progress}</b></color>/{skill.LevelExp}";
        }
    }
}
