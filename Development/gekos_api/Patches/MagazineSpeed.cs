using Comfort.Common;
using EFT;
using EFT.InventoryLogic;
using gekos_api.Logic;
using HarmonyLib;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;

namespace gekos_api.Patches
{
    //The game subtracts the Mag Drills bonus from the time magazine actions take, so a high enough bonus
    //makes them take no time or even a negative one. This makes the bonus divide the time instead
    static class MagazineSpeed
    {
        public static void Apply()
        {
            var harmony = new Harmony("gekos_api.magazinespeed");

            harmony.Patch(AccessTools.GetDeclaredConstructors(typeof(Player.PlayerInventoryController.LoadMagazineProcess), false).Single(),
                prefix: new HarmonyMethod(typeof(MagazineSpeed), nameof(Load)));

            harmony.Patch(AccessTools.GetDeclaredConstructors(typeof(Player.PlayerInventoryController.UnloadMagazineProcess), false).Single(),
                prefix: new HarmonyMethod(typeof(MagazineSpeed), nameof(Unload)));

            //Checking shares its time with the animation, so it has to be changed where it's calculated
            harmony.Patch(AccessTools.Method(typeof(Player.PlayerInventoryController), nameof(Player.PlayerInventoryController.InventoryCheckMagazine)),
                transpiler: new HarmonyMethod(typeof(MagazineSpeed), nameof(AdjustCheckTime)));
        }

        private static void Load(Magazine magazine, ref float loadOneAmmoSpeed)
        {
            loadOneAmmoSpeed = SkillMath.ConvertVanillaMagazineTime(loadOneAmmoSpeed, Singleton<GlobalConfiguration>.Instance.BaseLoadTime, magazine.LoadUnloadModifier);
        }

        private static void Unload(Magazine magazine, ref float loadOneAmmoSpeed)
        {
            loadOneAmmoSpeed = SkillMath.ConvertVanillaMagazineTime(loadOneAmmoSpeed, Singleton<GlobalConfiguration>.Instance.BaseUnloadTime, magazine.LoadUnloadModifier);
        }

        public static float Check(float vanillaTime, Magazine magazine)
        {
            return SkillMath.ConvertVanillaMagazineTime(vanillaTime, Singleton<GlobalConfiguration>.Instance.BaseCheckTime, magazine.CheckTimeModifier);
        }

        private static IEnumerable<CodeInstruction> AdjustCheckTime(IEnumerable<CodeInstruction> instructions)
        {
            int adjusted = 0;
            foreach (CodeInstruction instruction in instructions)
            {
                if (instruction.opcode == OpCodes.Stfld && instruction.operand is FieldInfo field && field.Name == "speed")
                {
                    //The calculated time is on the stack, about to be stored
                    yield return new CodeInstruction(OpCodes.Ldarg_1);
                    yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(MagazineSpeed), nameof(Check)));
                    adjusted++;
                }
                yield return instruction;
            }

            if (adjusted != 1)
            {
                Plugin.LogSource.LogError($"Expected to adjust one magazine check time but adjusted {adjusted}, checking magazines may behave incorrectly");
            }
        }
    }
}
