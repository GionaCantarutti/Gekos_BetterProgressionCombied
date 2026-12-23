using EFT;
using SPTushonka.Reflection.Il2Cpp;
using SPTushonka.Reflection.Utils;
using System;
using System.IO;
using UnityEngine;

namespace gekos_api.Helpers
{
    static class ModUtils
    {
        public static GameObject LoadGameObject(string bundleName, string assetName)
        {
            string bundlePath = Path.Combine(Plugin.AssetsFolder, bundleName);
            AssetBundle bundle = AssetBundle.LoadFromFile(bundlePath);
            if (bundle == null) throw new Exception($"Error loading bundle: {bundlePath}");

            GameObject asset = bundle.LoadAsset<GameObject>(assetName);
            if (asset == null) throw new Exception($"Bundle {bundlePath} has no asset called {assetName}");

            return asset;
        }

        //Null while there's no session yet, such as when the game is starting up
        public static Profile GetPlayerProfile()
        {
            return ClientAppUtils.GetClientApp()?.GetClientBackEndSession()?.Profile;
        }
    }
}
