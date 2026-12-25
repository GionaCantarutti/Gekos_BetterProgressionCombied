using EFT.UI.Matchmaker;
using HarmonyLib;
using SPTushonka.Reflection.Patching;
using System.Linq;
using System.Reflection;

namespace gekos_api.Game
{
    //Blocks Scav raids with the same flag the game uses for accounts that are banned from playing as a Scav
    class BlockScavSelectionHook : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.GetDeclaredMethods(typeof(MatchMakerSideSelectionScreen))
                .Single(m => m.Name == nameof(MatchMakerSideSelectionScreen.Show) && m.GetParameters().Length == 4);
        }

        //Set beforehand so that the PMC is the one that gets selected
        [PatchPrefix]
        private static void Prefix(MatchMakerSideSelectionScreen __instance)
        {
            __instance._scavDisabled = true;
        }

        //The last thing the original does is to set the flag depending on the actual bans of the account
        [PatchPostfix]
        private static void Postfix(MatchMakerSideSelectionScreen __instance)
        {
            __instance._scavDisabled = true;
        }
    }
}
