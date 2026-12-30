using EFT;
using EFT.UI;
using HarmonyLib;
using SPTushonka.Reflection.Patching;
using System;
using System.Reflection;

namespace gekos_api.Game.Modifiers
{
    //The Modifiers tab of the skills screen has been opened. Seasonal Character adds its own parts to it first
    class ModifiersListShownHook : ModulePatch
    {
        public static event Action<SeasonalPerksList, Profile> Shown;

        protected override MethodBase GetTargetMethod() => AccessTools.Method(typeof(SeasonalPerksList), nameof(SeasonalPerksList.Show));

        [PatchPostfix]
        [HarmonyPriority(Priority.Low)]
        private static void Postfix(SeasonalPerksList __instance, Profile profile)
        {
            try
            {
                Shown?.Invoke(__instance, profile);
            }
            catch (Exception e)
            {
                Hooks.Failed("add the button for buying modifiers", e);
            }
        }
    }

    //One of the pages with cards is opening. Has to run last, because Seasonal Character thinks that it's the page with the modifiers that everyone gets
    class CardsPageOpenedHook : ModulePatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.Method(typeof(SeasonalCommonPerksState), nameof(SeasonalCommonPerksState.RefreshTextsAndViews));

        //There are no modifiers to show on it
        [PatchPrefix]
        private static bool Prefix(SeasonalCommonPerksState __instance) => !CardsPage.IsOne(__instance);

        [PatchPostfix]
        [HarmonyPriority(Priority.Last)]
        private static void Postfix(SeasonalCommonPerksState __instance)
        {
            try
            {
                if (CardsPage.IsOne(__instance)) CardsPage.Opened();
            }
            catch (Exception e)
            {
                Hooks.Failed("show the prestige themes", e);
            }
        }
    }

    class ModifierClickedHook : ModulePatch
    {
        public static event Action<SeasonalPersonalPerkView> Clicked;

        protected override MethodBase GetTargetMethod() => AccessTools.Method(typeof(SeasonalPersonalPerkView), nameof(SeasonalPersonalPerkView.OnPointerClick));

        [PatchPostfix]
        private static void Postfix(SeasonalPersonalPerkView __instance)
        {
            try
            {
                Clicked?.Invoke(__instance);
            }
            catch (Exception e)
            {
                Hooks.Failed("react to a click on a modifier", e);
            }
        }
    }

    //The page for picking modifiers has drawn its cards, which it does again after every change
    class CreationPageShownHook : ModulePatch
    {
        public static event Action<SeasonalPersonalPerksState> Shown;

        protected override MethodBase GetTargetMethod() => AccessTools.Method(typeof(SeasonalPersonalPerksState), nameof(SeasonalPersonalPerksState.RefreshViews));

        [PatchPostfix]
        [HarmonyPriority(Priority.Low)]
        private static void Postfix(SeasonalPersonalPerksState __instance)
        {
            try
            {
                Shown?.Invoke(__instance);
            }
            catch (Exception e)
            {
                Hooks.Failed("change the page with the modifiers", e);
            }
        }
    }

    //Adds to the points that the picked modifiers cost and give
    class CreationPointsHook : ModulePatch
    {
        public static int FreePoints;

        protected override MethodBase GetTargetMethod() => AccessTools.Method(typeof(SeasonalPersonalPerksState), nameof(SeasonalPersonalPerksState.RecalculatePoints));

        [PatchPostfix]
        private static void Postfix(SeasonalPersonalPerksState __instance)
        {
            try
            {
                __instance._pointsBalance += FreePoints;
                __instance.ShowPoints();
            }
            catch (Exception e)
            {
                Hooks.Failed("add the free modifier points", e);
            }
        }
    }

    //The screen for creating a character is being set up. The screen itself is a generic class, which patches don't reach
    class CreationStartedHook : ModulePatch
    {
        public static event Action<EftAccountSideSelectionScreen> Started;

        protected override MethodBase GetTargetMethod() => AccessTools.Method(typeof(SideSelectionState), nameof(SideSelectionState.Init));

        [PatchPostfix]
        private static void Postfix(SideSelectionState __instance)
        {
            try
            {
                var screen = __instance.GetComponentInParent<EftAccountSideSelectionScreen>(true);
                if (screen != null) Started?.Invoke(screen);
            }
            catch (Exception e)
            {
                Hooks.Failed("add the prestige themes to character creation", e);
            }
        }
    }
}
