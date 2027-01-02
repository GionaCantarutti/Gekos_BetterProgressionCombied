using BepInEx;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using gekos_api.Features;
using gekos_api.Features.Athletics;
using gekos_api.Features.Improvements;
using gekos_api.Features.Modifiers;
using gekos_api.Features.SkillPoints;
using gekos_api.Game;
using gekos_api.Game.Skills;
using gekos_api.Game.Trading;
using gekos_api.Helpers;
using SPTushonka.Reflection.Patching;
using System;
using System.IO;
using System.Reflection;
using UnityEngine;

namespace gekos_api
{
    [BepInPlugin("com.geko.gekosbetterprogression", "Geko's Better Progression", "3.5.0")]
    [BepInDependency("com.sptushonka.core")]
    [BepInDependency(SeasonalCharacterClient.GUID, BepInDependency.DependencyFlags.SoftDependency)]
    //Found by name, which only works for mods that were loaded before
    [BepInDependency(SkillBonusMultipliers.SKILLS_EXTENDED, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(AthleticsSkill.CLASSIC_MOVEMENT, BepInDependency.DependencyFlags.SoftDependency)]
    public class Plugin : BasePlugin
    {
        public static Plugin Instance;
        public static ManualLogSource LogSource;
        public static string PluginFolder = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
        public static string AssetsFolder = Path.Combine(PluginFolder, "Assets");

        public override void Load()
        {
            Instance = this;
            LogSource = Log;

            //Button in the F12 menu that opens the settings page of the server
            Try("settings page button", () => SettingsPageButton.Add(Config));

            Try("GP icon fix", GpIcon.Enable);

            Try("minimum price fix", () =>
            {
                MinimumPrice.Enable();
                Hooks.Enable(new SalePriceHook());
            });

            Try("dogtag price multiplier", () =>
            {
                DogtagsConfig dogtags = ConfigHandler.GetMiscConfig().refDogtags;
                if (dogtags.priceMultiplier != 1) DogtagPrice.Enable(dogtags);
            });

            Try("Scav raids block", () =>
            {
                if (ConfigHandler.GetMiscConfig().disableScavRaids) Hooks.Enable(new BlockScavSelectionHook());
            });

            Try("skill XP multipliers", SkillXpMultipliers.Enable);

            Try("bot level up notification fix", () => Hooks.Enable(new BotLevelUpNotificationHook()));

            Try("skill buff multipliers", () =>
            {
                SkillBonusMultipliers.Enable();
                Hooks.Enable(new BonusesHook());
            });

            Try("speed multiplier", SkillBonusMultipliers.EnableSpeed);

            Try("magazine speed", () =>
            {
                if (ConfigHandler.GetSkillsConfig().enable) MagazineSpeed.Enable();
            });

            Try("skill points", () =>
            {
                PointsConfig pointsConfig = ConfigHandler.GetPointsConfig();
                if (!pointsConfig.enable) return; //Do not enable patches if module is disabled

                //The ones that keep XP correct have to come first
                Hooks.Enable(LevelMode.Hooks());
                PmcSkills.Enable();
                SkillPointsState.Initialize(pointsConfig, ConfigHandler.GetAthleticsConfig().enable);
                SkillPointsFeature.Enable();
            });

            Try("skill coins", () =>
            {
                if (ConfigHandler.GetPointsConfig().enable) SkillCoins.Enable();
            });

            Try("numbers on the tabs", () =>
            {
                if (ConfigHandler.GetPointsConfig() is { enable: true, showPointsOnTab: true }) PointsNumbers.Enable();
            });

            //The server only turns this on if Seasonal Character is installed there
            if (IsInstalled(SeasonalCharacterClient.GUID))
            {
                Try("buying modifiers", () =>
                {
                    if (ConfigHandler.GetModifiers().enable && ConfigHandler.GetPointsConfig().enable) ModifierShop.Enable();
                });

                Try("modifiers of new characters", CreationPage.Enable);
            }

            Try("prestige themes", () =>
            {
                if (ConfigHandler.GetEvents().enable) ThemePage.Enable();
            });

            Try("Athletics", () =>
            {
                AthleticsConfig athletics = ConfigHandler.GetAthleticsConfig();
                if (!athletics.enable) return;

                AthleticsSkill.Enable(athletics);
                AthleticsXp.Enable(athletics.xp);
                AddComponent<AthleticsXp>();
            });

            Try("skill improvements", () =>
            {
                if (ConfigHandler.GetSkillsConfig() is { enable: true, improvements.enable: true } skills) SkillImprovements.Enable(skills.improvements);
            });

            Try("elite effects in tooltips", () =>
            {
                if (ConfigHandler.GetSkillsConfig() is not { enable: true, showEliteEffects: true }) return;
                EliteEffectsHook.Multiplier = SkillBonusMultipliers.Of;
                Hooks.Enable(new EliteEffectsHook());
            });

            Try("profile watcher", () =>
            {
                if (PmcSkills.Enabled) AddComponent<ProfileWatcher>();
            });

            ModulePatch.Summarise("Geko's Better Progression");
            LogSource.LogInfo("Geko's API loaded!");
        }

        public static bool IsInstalled(string guid) => IL2CPPChainloader.Instance.Plugins.ContainsKey(guid);

        //A game update breaking one feature shouldn't take the others down with it
        public static void Try(string feature, Action enable)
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
}
