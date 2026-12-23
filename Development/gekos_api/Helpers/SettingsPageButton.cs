using BepInEx.Configuration;
using gekos_api.Logic;
using SPTushonka.Common.Http;
using System;
using UnityEngine;

namespace gekos_api.Helpers
{
    //The settings themselves are all on the server, the F12 menu only gets a button that opens their page
    static class SettingsPageButton
    {
        private static string problem = "";

        public static void Add(ConfigFile config)
        {
            //There's nothing to save, without this a config file with a useless option would show up
            config.SaveOnConfigSet = false;

            config.Bind("Settings", "Open settings page", "", new ConfigDescription(
                "Opens the settings of Geko's Better Progression in your browser. Changes need a restart of the server and the game",
                null,
                new ConfigurationManagerAttributes { CustomDrawer = Draw, HideDefaultButton = true, HideSettingName = true }));
        }

        private static void Draw(ConfigEntryBase entry)
        {
            GUILayout.BeginVertical();
            if (GUILayout.Button("Open settings page in the browser")) Open();
            if (problem.Length > 0) GUILayout.Label(problem);
            GUILayout.EndVertical();
        }

        private static void Open()
        {
            try
            {
                SettingsPageConfig page = ConfigHandler.GetSettingsPage();
                Application.OpenURL(PageAddress.Of(RequestHandler.Host, page.path, page.localPort));
                problem = "";
            }
            catch (Exception e)
            {
                problem = "Couldn't reach the server, is it still running?";
                Plugin.LogSource.LogError($"Failed to open the settings page: {e}");
            }
        }
    }

    //The menu looks for a class with this exact name and reads the fields it knows
    internal sealed class ConfigurationManagerAttributes
    {
        public Action<ConfigEntryBase> CustomDrawer;
        public bool? HideDefaultButton;
        public bool? HideSettingName;
    }
}
