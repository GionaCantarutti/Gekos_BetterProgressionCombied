using EFT.UI;
using HarmonyLib;
using SPTushonka.Reflection.Patching;
using System;
using System.Reflection;
using TMPro;
using UnityEngine;

namespace gekos_api.Patches
{
    class AvailableSkillPointsUI : ModulePatch
    {
        private const string POINTS_OBJECT_NAME = "Available Points Text";
        private static TextMeshProUGUI tmp;

        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(SkillsAndMasteringScreen), nameof(SkillsAndMasteringScreen.Show));
        }

        [PatchPostfix]
        static void Postfix(SkillsAndMasteringScreen __instance)
        {
            try
            {
                HandlePointsText(__instance);
            }
            catch (Exception e)
            {
                Plugin.LogSource.LogError($"Failed to show the available skill points: {e}");
            }
        }

        private static void HandlePointsText(SkillsAndMasteringScreen screen)
        {
            Transform progressPanel = Find(Find(screen.transform, "TopPanel"), "Progress Panel");

            Transform existing = progressPanel.Find(POINTS_OBJECT_NAME);
            if (existing != null)
            {
                tmp = existing.GetComponent<TextMeshProUGUI>();
                UpdatePoints();
                return;
            }

            Transform currentText = Find(progressPanel, "Current Text");

            GameObject availableLevels = UnityEngine.Object.Instantiate(currentText.gameObject);
            availableLevels.name = POINTS_OBJECT_NAME;
            availableLevels.transform.SetParent(progressPanel);

            RectTransform rt = availableLevels.GetComponent<RectTransform>();
            rt.position = new Vector3(currentText.position.x * 1.8f, currentText.position.y, rt.position.z);
            rt.localScale = Vector3.one;

            tmp = availableLevels.GetComponent<TextMeshProUGUI>();
            UpdatePoints();
        }

        private static Transform Find(Transform parent, string name)
        {
            Transform child = parent.Find(name);
            if (child == null) throw new Exception($"\"{parent.name}\" has no child called \"{name}\"");
            return child;
        }

        public static void UpdatePoints()
        {
            if (tmp == null) return;
            int pointsVal = SkillPointsState.AvailablePoints();
            string points = pointsVal > 0 ? $"<color=#85FF9E>{pointsVal}</color>" : $"{pointsVal}";
            tmp.text = $"<color=#949286>available points: </color> {points}";
        }
    }
}
