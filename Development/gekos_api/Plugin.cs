using BepInEx;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using gekos_api.Helpers;
using gekos_api.Patches;
using SPTushonka.Reflection.Patching;
using SPTushonka.Reflection.Utils;
using System;
using System.IO;
using System.Reflection;
using UnityEngine;

namespace gekos_api
{
    [BepInPlugin("com.geko.gekosbetterprogression", "Geko's Better Progression", "3.0.0")]
    [BepInDependency("com.sptushonka.core")]
    public class Plugin : BasePlugin
    {
        public static ManualLogSource LogSource;
        public static string PluginFolder = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
        public static string AssetsFolder = Path.Combine(PluginFolder, "Assets");

        public override void Load()
        {
            LogSource = Log;

            //Button in the F12 menu that opens the settings page of the server
            Try("settings page button", () => SettingsPageButton.Add(Config));

            //Fix GP icon
            Try("GP icon fix", () => new GPFix().Enable());

            //Make it so that items whose sale price is close to 0 are sold for 1 instead of being unsellable
            Try("minimum price fix", () => new MinPriceFix().Enable());

            //Multiply what Ref pays for dogtags
            Try("dogtag price multiplier", () =>
            {
                DogtagsConfig dogtags = ConfigHandler.GetMiscConfig().refDogtags;
                if (dogtags.priceMultiplier != 1) new DogtagPrice(dogtags).Enable();
            });

            Try("Scav raids block", () =>
            {
                if (ConfigHandler.GetMiscConfig().disableScavRaids) new DisableScav().Enable();
            });

            //Apply skill XP multipliers
            Try("skill XP multipliers", () => new SkillsMultipliers().Enable());

            //Apply skill buff multipliers
            Try("skill buff multipliers", () => new SkillBuffModifiers().Enable());

            Try("magazine speed", () =>
            {
                if (!ConfigHandler.GetSkillsConfig().enable) return;

                //Make Mag Drills speed up magazine actions without ever making them instant or broken
                new LoadMagazineSpeed().Enable();
                new UnloadMagazineSpeed().Enable();
                new CheckMagazineSpeed().Enable();
            });

            Try("skill points", () =>
            {
                PointsConfig pointsConfig = ConfigHandler.GetPointsConfig();
                if (!pointsConfig.enable) return; //Do not enable patches if module is disabled

                SkillPointsState.Initialize(pointsConfig);
                //Make XP related methods use the native level of the skill instead of the modified one.
                //Without all of these the added levels would corrupt XP gains, so they have to come first
                LevelMode.Apply();
                //Tell apart the PMC's skills from the ones of Scavs and bots
                new ProfileRegistration().Enable();
                //Apply patch to add the additional skill levels
                new AdditionalSkillLevels().Enable();
                //Patch that creates the + and - buttons in the skills tab
                new SkillButtons().Enable();
                new SkillIconProgress().Enable();
                //Patch that creates the skills points UI element
                new AvailableSkillPointsUI().Enable();
                AddComponent<ProfileWatcher>();
            });

            ModulePatch.Summarise("Geko's Better Progression");
            LogSource.LogInfo("Geko's API loaded!");
        }

        //A game update breaking one feature shouldn't take the others down with it
        private static void Try(string feature, Action enable)
        {
            try
            {
                enable();
            }
            catch (Exception e)
            {
                LogSource.LogError($"Failed to enable {feature}: {e}");
            }
        }
    }

    //Notices when a profile gets loaded or replaced
    public class ProfileWatcher : MonoBehaviour
    {
        private const float INTERVAL = .5f;

        private float sinceCheck;
        private bool reportedFailure;

        public ProfileWatcher(IntPtr pointer) : base(pointer) { }

        private void Update()
        {
            sinceCheck += Time.unscaledDeltaTime;
            if (sinceCheck < INTERVAL) return;
            sinceCheck = 0;

            try
            {
                SkillPointsState.Refresh();
                reportedFailure = false;
            }
            catch (Exception e)
            {
                if (!reportedFailure) Plugin.LogSource.LogError($"Failed to load skill points: {e}");
                reportedFailure = true;
            }
        }
    }
}
