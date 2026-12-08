using BepInEx;
using BepInEx.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using gekos_api.Patches;
using EFT.InventoryLogic;
using gekos_api.Helpers;
using TMPro;
using UnityEngine;
using System.Reflection;
using System.IO;
using SPT.Reflection.Utils;
using EFT;
using System.Collections;

namespace gekos_api
{
    [BepInPlugin("com.geko.gekosbetterprogression", "gekos_api", "2.2.2")]
    public class Plugin : BaseUnityPlugin
    {
        public static ManualLogSource LogSource;
        public static string PluginFolder = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
        public static string AssetsFolder = Path.Combine(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location), "Assets");

        private void Awake() {
            LogSource = Logger;

            //Fix GP icon
            new GPFix().Enable();

            //Make it so that items whose sale price is close to 0 are sold for 1 instead of being unsellable
            new MinPriceFix().Enable();

            //Apply skill XP multipliers
            new SkillsMultipliers().Enable();

            //Apply skill buff multipliers
            new SkillBuffMulti1().Enable();
            new SkillBuffMulti2().Enable();
            new SkillBuffMulti3().Enable();
            new SkillBuffMulti4().Enable();

            if (ConfigHandler.GetSkillsConfig().enable)
            {
                //Make Mag Drills speed up magazine actions without ever making them instant or broken
                MagazineSpeed.Apply();
            }

            PointsConfig pointsConfig = ConfigHandler.GetPointsConfig();
            if (pointsConfig.enable) //Do not enable patches if module is disabled
            {
                SkillPointsState.Initialize(pointsConfig);
                //Make XP related methods use the native level of the skill instead of the modified one
                LevelMode.Apply();
                //Tell apart the PMC's skills from the ones of Scavs and bots
                new ProfileRegistration().Enable();
                //Apply patch to add the additional skill levels
                new AdditionalSkillLevels().Enable();
                //Patch that creates the + and - buttons in the skills tab
                new SkillButtons().Enable();
                //Patch that creates the skills points UI element
                new AvailableSkillPointsUI().Enable();
                StartCoroutine(WatchProfile());
            }

            LogSource.LogInfo("Geko's API fully loaded!");
        }

        private IEnumerator WatchProfile()
        {
            bool reportedFailure = false;
            var wait = new WaitForSeconds(.5f);

            while (true)
            {
                //There's no session yet while the game is starting up
                if (ClientAppUtils.GetClientApp()?.GetClientBackEndSession() != null)
                {
                    try
                    {
                        SkillPointsState.Refresh();
                        reportedFailure = false;
                    }
                    catch (Exception e)
                    {
                        if (!reportedFailure) Logger.LogError($"Failed to load skill points: {e}");
                        reportedFailure = true;
                    }
                }
                yield return wait;
            }
        }

    }
}
