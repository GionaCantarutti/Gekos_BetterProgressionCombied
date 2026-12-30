using Comfort.Common;
using EFT;
using HarmonyLib;
using SPTushonka.Reflection.Patching;
using SPTushonka.Reflection.Utils;
using System;
using System.Reflection;

namespace gekos_api.Game
{
    //Called for every profile the game builds, bots and Scavs included
    class ProfileCreatedHook : ModulePatch
    {
        public static event Action<Profile> Created;

        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Constructor(typeof(Profile), new[] { typeof(ProfileDescriptor) });
        }

        [PatchPostfix]
        private static void Postfix(Profile __instance)
        {
            try
            {
                Created?.Invoke(__instance);
            }
            catch (Exception e)
            {
                Hooks.Failed("register a profile", e);
            }
        }
    }

    static class Characters
    {
        //The PMC that is logged in. Null while there's no session yet, such as when the game is starting up
        public static Profile Pmc()
        {
            return ClientAppUtils.GetClientApp()?.GetClientBackEndSession()?.Profile;
        }

        //The Scav of the player, as shown in the menu. Null while there's no session yet
        public static Profile PlayerScav()
        {
            return ClientAppUtils.GetClientApp()?.GetClientBackEndSession()?.ProfileOfPet;
        }

        public static bool InRaid
        {
#pragma warning disable CS0618 //The game marks it as obsolete but offers no replacement
            get => InGameStatus.InRaid;
#pragma warning restore CS0618
        }

        //The character being played, PMC or Scav, from the start of the raid until it ends or the character dies. Null otherwise
        public static Player InCurrentRaid()
        {
            if (!InRaid || !Singleton<GameWorld>.Instantiated || !Singleton<AbstractGame>.Instantiated) return null;
            if (Singleton<AbstractGame>.Instance.Status != GameStatus.Started) return null;

            Player player = Singleton<GameWorld>.Instance.MainPlayer;
            return player != null && player.HealthController.IsAlive ? player : null;
        }

        //The level is stored per game mode, and SPT uses the PvE one. SelectedPrestigeLevel must not be used here:
        //the player can switch which mode's prestige is on display, and that would reset the points
        public static int Prestige(this Profile profile)
        {
            return Math.Max(profile.Info.GetPrestigeLevel(EGameMode.Pve), profile.Info.GetPrestigeLevel(EGameMode.Regular));
        }

        //Changes when the profile gets wiped
        public static int RegistrationDate(this Profile profile) => profile.Info.RegistrationDate;

        public static int Level(this Profile profile) => profile.Info.Level;
    }
}
