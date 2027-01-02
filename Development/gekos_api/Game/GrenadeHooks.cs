using Comfort.Common;
using EFT;
using EFT.InputSystem;
using EFT.InventoryLogic;
using EFT.Settings;
using HarmonyLib;
using SPTushonka.Reflection.Patching;
using System;
using System.Reflection;
using UnityEngine;

namespace gekos_api.Game
{
    //Lets a feature change how fast the animations of a grenade are, from taking it out to throwing it
    class GrenadeSpeedHook : ModulePatch
    {
        public static Func<Player, float> Speed;

        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(Player.BaseGrenadeHandsController), nameof(Player.BaseGrenadeHandsController.Spawn));
        }

        [PatchPrefix]
        private static void Prefix(Player.BaseGrenadeHandsController __instance, ref float animationSpeed)
        {
            try
            {
                if (Speed != null && __instance._player.IsYourPlayer) animationSpeed *= Speed(__instance._player);
            }
            catch (Exception e)
            {
                Hooks.Failed("change the speed of a grenade throw", e);
            }
        }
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

    //The player pressed the key that takes out a grenade. A feature can hold that back to see how long it stays pressed
    class GrenadeKeyHook : ModulePatch
    {
        //Returns true if it takes care of the key
        public static Func<Player, bool> Pressed;

        private static PlayerInputTranslator translator;
        private static bool released;

        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(PlayerInputTranslator), nameof(PlayerInputTranslator.SetRandomGrenadeInHands));
        }

        [PatchPrefix]
        private static bool Prefix(PlayerInputTranslator __instance)
        {
            if (released || Pressed == null) return true;
            try
            {
                Player player = __instance._player;
                //The game would take out another grenade in the middle of a quick throw
                if (player.HandsController is Player.QuickGrenadeThrowHandsController) return false;
                //With one already in hands the key switches to the next
                if (player.HandsController?.Item is ThrowWeap || !IsHeld() || !Pressed(player)) return true;

                translator = __instance;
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

            released = true;
            QuickThrowHook.Active = throwRightAway;
            try
            {
                waiting.SetRandomGrenadeInHands();
            }
            finally
            {
                released = false;
                QuickThrowHook.Active = false;
            }
        }

        //False for keys that only react once they are let go, and for the mouse wheel
        public static bool IsHeld()
        {
            foreach (KeyGroup binding in Singleton<SettingsManager>.Instance.Control.Settings.GetAllKeyBindings())
            {
                if (binding.keyName != EGameKey.PressThrowGrenade && binding.keyName != EGameKey.ThrowGrenade) continue;
                foreach (InputSource variant in binding.variants)
                {
                    if (!variant.isAxis && IsHeld(variant)) return true;
                }
            }
            return false;
        }

        private static bool IsHeld(InputSource variant)
        {
            foreach (KeyCode key in variant.keyCode)
            {
                if (!Input.GetKey(key)) return false;
            }
            return variant.keyCode.Count > 0;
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
