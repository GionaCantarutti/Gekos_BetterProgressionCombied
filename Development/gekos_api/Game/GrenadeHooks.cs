using Comfort.Common;
using EFT;
using EFT.InputSystem;
using EFT.InventoryLogic;
using EFT.Settings;
using HarmonyLib;
using SPTushonka.Reflection.Patching;
using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace gekos_api.Game
{
    //Lets a feature change how fast the animations of a grenade are, from taking it out to throwing it
    static class GrenadeSpeed
    {
        public static Func<Player, float> Multiplier;

        public static float Of(Player player)
        {
            try
            {
                return Multiplier != null && player.IsYourPlayer ? Multiplier(player) : 1f;
            }
            catch (Exception e)
            {
                Hooks.Failed("change the speed of a grenade throw", e);
                return 1f;
            }
        }
    }

    class GrenadeSpeedHook : ModulePatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.Method(typeof(Player.GrenadeHandsController), nameof(Player.GrenadeHandsController.Spawn));
        [PatchPrefix] private static void Prefix(Player.GrenadeHandsController __instance, ref float animationSpeed) => animationSpeed *= GrenadeSpeed.Of(__instance._player);
    }

    //Once the grenade is in the hands the game goes back to the normal speed, so throwing it needs it again. Low throws start here too
    class GrenadeThrowSpeedHook : ModulePatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.Method(typeof(Player.GrenadeHandsController.HighThrowOperation), nameof(Player.GrenadeHandsController.HighThrowOperation.Start));

        [PatchPostfix]
        private static void Postfix(Player.GrenadeHandsController.HighThrowOperation __instance)
        {
            float speed = GrenadeSpeed.Of(__instance.Controller._player);
            if (speed != 1f) __instance.Controller.FirearmsAnimator.SetAnimationSpeed(speed);
        }
    }

    class QuickThrowSpeedHook : ModulePatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.Method(typeof(Player.QuickGrenadeThrowHandsController), nameof(Player.QuickGrenadeThrowHandsController.Spawn));
        [PatchPrefix] private static void Prefix(Player.QuickGrenadeThrowHandsController __instance, ref float animationSpeed) => animationSpeed *= GrenadeSpeed.Of(__instance._player);
    }

    //Lets a feature add to the strength of throws. The game only looks at the bonus of Strength, so that one gets raised during the throw
    class GrenadeStrengthHook : ModulePatch
    {
        public static Func<Player, float> Bonus;

        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(Player.BaseGrenadeHandsController), nameof(Player.BaseGrenadeHandsController.Throw));
        }

        [PatchPrefix]
        private static void Prefix(Player.BaseGrenadeHandsController __instance, out (SkillManager.FloatBuff buff, float value) __state)
        {
            __state = default;
            try
            {
                if (Bonus == null || !__instance._player.IsYourPlayer) return;
                SkillManager.FloatBuff strength = __instance._player.Skills.StrengthBuffThrowDistanceInc;
                __state = (strength, strength.Value);
                strength.Value += Bonus(__instance._player);
            }
            catch (Exception e)
            {
                Hooks.Failed("change the strength of a throw", e);
            }
        }

        [PatchFinalizer]
        private static void Finalizer((SkillManager.FloatBuff buff, float value) __state)
        {
            if (__state.buff != null) __state.buff.Value = __state.value;
        }
    }

    enum GrenadeKeyReaction { TakeOut, Wait, ThrowRightAway }

    //The player used the key that takes out a grenade. Depending on the key's settings this happens when it's pressed or once it's let go.
    //A feature can hold it back to see how long it stays pressed
    class GrenadeKeyHook : ModulePatch
    {
        public static Func<Player, GrenadeKeyReaction> Used;

        private static PlayerInputTranslator translator;
        private static bool continuing;
        private static KeyCode[][] keys;

        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(PlayerInputTranslator), nameof(PlayerInputTranslator.SetRandomGrenadeInHands));
        }

        [PatchPrefix]
        private static bool Prefix(PlayerInputTranslator __instance)
        {
            if (continuing || Used == null) return true;
            try
            {
                Player player = __instance._player;
                //The game would take out another grenade in the middle of a quick throw
                if (player.HandsController is Player.QuickGrenadeThrowHandsController) return false;
                //With one already in hands the key switches to the next
                if (player.HandsController?.Item is ThrowWeap) return true;

                GrenadeKeyReaction reaction = Used(player);
                //The player might have changed the key
                keys = null;
                if (reaction == GrenadeKeyReaction.TakeOut) return true;

                translator = __instance;
                if (reaction == GrenadeKeyReaction.ThrowRightAway) Continue(throwRightAway: true);
                return false;
            }
            catch (Exception e)
            {
                Hooks.Failed("react to the grenade key", e);
                return true;
            }
        }

        //Does what the game would have done when the key was pressed. It checks if the player can use their hands and picks the grenade
        public static void Continue(bool throwRightAway)
        {
            PlayerInputTranslator waiting = translator;
            translator = null;
            if (waiting == null || !waiting._player.HealthController.IsAlive) return;

            continuing = true;
            QuickThrowHook.Active = throwRightAway;
            try
            {
                waiting.SetRandomGrenadeInHands();
            }
            finally
            {
                continuing = false;
                QuickThrowHook.Active = false;
            }
        }

        //Never true for the mouse wheel
        public static bool IsHeld()
        {
            keys ??= FindKeys();
            foreach (KeyCode[] combination in keys)
            {
                if (Array.TrueForAll(combination, Input.GetKey)) return true;
            }
            return false;
        }

        private static KeyCode[][] FindKeys()
        {
            var found = new List<KeyCode[]>();
            foreach (KeyGroup binding in Singleton<SettingsManager>.Instance.Control.Settings.GetAllKeyBindings())
            {
                if (binding.keyName != EGameKey.PressThrowGrenade && binding.keyName != EGameKey.ThrowGrenade) continue;
                foreach (InputSource variant in binding.variants)
                {
                    if (!variant.isAxis && variant.keyCode.Count > 0) found.Add(variant.keyCode.ToArray());
                }
            }
            return found.ToArray();
        }
    }

    //Throws the grenade that the game is about to take out. This is also how the quick knife attack works, the last weapon comes back on its own
    class QuickThrowHook : ModulePatch
    {
        public static bool Active;

        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(Player), nameof(Player.SetItemInHands));
        }

        [PatchPrefix]
        private static bool Prefix(Player __instance, Item item, Callback<IHandsController> callback)
        {
            if (!Active || item is not ThrowWeap grenade) return true;
            try
            {
                //The callback that the game uses here does nothing, so it doesn't matter that it's for another kind of result
                __instance.SetInHandsForQuickUse(grenade, new Callback<IQuickGrenadeThrowController>(callback.Pointer));
                return false;
            }
            catch (Exception e)
            {
                Hooks.Failed("throw a grenade right away", e);
                return true;
            }
        }
    }
}
