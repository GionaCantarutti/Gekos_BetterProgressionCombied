using EFT;
using HarmonyLib;
using SPTushonka.Reflection.Patching;
using System;
using System.Reflection;

namespace gekos_api.Game
{
    //Lets a feature change how loud the steps and movements of the player sound to the player. Everything the game plays for them goes through this,
    //and it's only about what comes out of the speakers. Bots don't hear it, and the characters of other players use a different class
    class OwnStepsHook : ModulePatch
    {
        public static Func<Player, float> Volume;

        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(Player), nameof(Player.CalculateMovementVolumeDefaultMultiplier));
        }

        [PatchPostfix]
        private static void Postfix(Player __instance, ref float __result)
        {
            try
            {
                if (Volume != null && __instance.IsYourPlayer) __result *= Volume(__instance);
            }
            catch (Exception e)
            {
                Hooks.Failed("change the volume of a step", e);
            }
        }
    }

    //Lets a feature change from how far away the player hears the steps and movements of others. The game can do this by itself, but only for the characters
    //of other players and not for bots
    static class Hearing
    {
        //1 is the normal range
        public static Func<float> Range;

        public static float RangeOf(Player player)
        {
            try
            {
                //Mods for multiplayer can have characters that do it the game's way
                return Range == null || player.IsYourPlayer || player.ProtagonistHearing != 1f ? 1f : Range();
            }
            catch (Exception e)
            {
                Hooks.Failed("change the range of a step", e);
                return 1f;
            }
        }
    }

    //How far a sound goes
    class StepRangeHook : ModulePatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.Method(typeof(Player), nameof(Player.CalculateMovementRolloff));
        [PatchPostfix] private static void Postfix(Player __instance, ref float __result) => __result *= Hearing.RangeOf(__instance);
    }

    //Characters that are too far away don't even play one
    class StepCheckHook : ModulePatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.Method(typeof(Player), nameof(Player.CheckSurface));
        [PatchPrefix] private static void Prefix(Player __instance, ref float range) => range *= Hearing.RangeOf(__instance);
    }
}
