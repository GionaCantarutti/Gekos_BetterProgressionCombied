using EFT;
using EFT.Ballistics;
using HarmonyLib;
using SPTushonka.Reflection.Patching;
using System;
using System.Reflection;
using UnityEngine;

namespace gekos_api.Game
{
    static class ShotsAtPlayer
    {
        //Someone shot at the player, and either hit or came close
        public static event Action<IPlayer> Fired;

        public static void Report(IPlayer shooter)
        {
            try
            {
                if (shooter != null && !shooter.IsYourPlayer) Fired?.Invoke(shooter);
            }
            catch (Exception e)
            {
                Hooks.Failed("react to being shot at", e);
            }
        }

        //The AI ones too, they have the side of the PMC they pretend to be
        public static bool IsPmc(this IPlayer player) => player.Side == EPlayerSide.Usec || player.Side == EPlayerSide.Bear;
    }

    //The game looks for bullets passing by the player to play their sound
    class NearMissHook : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(FlyingBulletSoundPlayer), nameof(FlyingBulletSoundPlayer.PlaySound));
        }

        //The normal goes from the player to the closest point of the bullet's path
        [PatchPostfix]
        private static void Postfix(FlyingBulletSoundPlayer __instance, Shot shot, Vector3 normal)
        {
            //Same distance past which the sound isn't played, about 10 meters
            if (normal.magnitude <= __instance._minMaxRadius.y) ShotsAtPlayer.Report(shot?.Player?.iPlayer);
        }
    }

    //Bullets that hit don't always count as near misses. The method that deals the damage gets it as a big struct, which isn't
    //safe to receive in a patch, while this one is called by it right after working out who did it
    class HitHook : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(Player), nameof(Player.ApplyHitDebuff));
        }

        [PatchPostfix]
        private static void Postfix(Player __instance, EDamageType damageType)
        {
            if (damageType == EDamageType.Bullet && __instance.IsYourPlayer) ShotsAtPlayer.Report(__instance.LastAggressor);
        }
    }
}
