using EFT;
using EFT.HealthSystem;
using EFT.InventoryLogic;
using gekos_api.Logic;
using HarmonyLib;
using SPTushonka.Reflection.Patching;
using System;
using System.Linq;
using System.Reflection;

namespace gekos_api.Game
{
    //Surgery brought a destroyed limb back. The game gives it 1 health
    class LimbRestoredHook : ModulePatch
    {
        public static event Action<Player, EBodyPart> Restored;

        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(ActiveHealthController), nameof(ActiveHealthController.RestoreBodyPart));
        }

        [PatchPostfix]
        private static void Postfix(ActiveHealthController __instance, EBodyPart bodyPart, bool __result)
        {
            if (!__result) return;
            try
            {
                Restored?.Invoke(__instance.Player, bodyPart);
            }
            catch (Exception e)
            {
                Hooks.Failed("react to surgery", e);
            }
        }
    }

    //The game stops characters from moving while they are doing surgery. This lets a feature allow it
    class SurgeryMovementHook : ModulePatch
    {
        public static Func<Player, bool> CanMove;

        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(Player), nameof(Player.OnHealthEffectAdded));
        }

        [PatchPrefix]
        private static void Prefix(Player __instance, out bool __state)
        {
            __state = __instance.MovementContext.PhysicalConditionIs(EPhysicalCondition.HealingLegs);
        }

        [PatchPostfix]
        private static void Postfix(Player __instance, bool __state)
        {
            try
            {
                if (__state || !__instance.MovementContext.PhysicalConditionIs(EPhysicalCondition.HealingLegs)) return;
                if (!IsSurgery(__instance) || CanMove?.Invoke(__instance) != true) return;
                __instance.MovementContext.SetPhysicalCondition(EPhysicalCondition.HealingLegs, false);
            }
            catch (Exception e)
            {
                Hooks.Failed("allow moving during surgery", e);
            }
        }

        //Splints stop movement too
        private static bool IsSurgery(Player player)
        {
            return player.HandsController?.Item is Meds meds && meds.HealthEffectsComponent.AffectsAny(EDamageEffectType.DestroyedPart);
        }
    }

    static class Health
    {
        private static readonly EBodyPart[] parts = { EBodyPart.Head, EBodyPart.Chest, EBodyPart.Stomach, EBodyPart.LeftArm, EBodyPart.RightArm, EBodyPart.LeftLeg, EBodyPart.RightLeg };

        public static bool IsBleeding(this Player player)
        {
            foreach (ActiveHealthController.Effect effect in player.ActiveHealthController._effects)
            {
                if (effect is ActiveHealthController.Bleeding) return true;
            }
            return false;
        }

        //Always in the same order
        public static Limb[] Limbs(this Player player) => parts.Select(part => Limb(player, part)).ToArray();

        public static Limb Limb(this Player player, EBodyPart part)
        {
            var state = player.ActiveHealthController._bodyState[part];
            return new Limb { Health = state.Health.Current, Maximum = state.Health.Maximum, Destroyed = state.IsDestroyed };
        }

        public static void Heal(this Player player, EBodyPart part, float health)
        {
            if (health > 0f) player.ActiveHealthController.ChangeHealth(part, health, DamageHelper.Existence);
        }

        public static void Heal(this Player player, float[] limbs)
        {
            for (int i = 0; i < parts.Length; i++) player.Heal(parts[i], limbs[i]);
        }

        //What the upgrades of the hideout add to health regeneration, in health per hour
        public static float HideoutRegeneration(Profile pmc)
        {
            double total = 0;
            foreach (Bonus bonus in pmc.Bonuses)
            {
                if (bonus != null && bonus.BonusType == EBonusType.HealthRegeneration) total += bonus.Value;
            }
            return (float)total;
        }
    }
}
