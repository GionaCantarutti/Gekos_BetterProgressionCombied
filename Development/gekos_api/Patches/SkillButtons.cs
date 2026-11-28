using EFT;
using EFT.UI;
using gekos_api.Helpers;
using HarmonyLib;
using SPT.Reflection.Patching;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace gekos_api.Patches
{

    class SkillButtons : ModulePatch
    {
        private const string OBJECT_NAME = "skillpoint_buttons";

        private static GameObject buttonsPrefab;
        private static TMP_FontAsset font;
        private static Material fontMaterial;

        private static PointsConfig config;

        private static Dictionary<ESkillId, GameObject> upButtons;
        private static Dictionary<ESkillId, GameObject> downButtons;

        static SkillButtons()
        {
            buttonsPrefab = ModUtils.LoadGameObject("skillsbutton.bundle", "Buttons Panel");
            config = ConfigHandler.GetPointsConfig();
            upButtons = new Dictionary<ESkillId, GameObject>();
            downButtons = new Dictionary<ESkillId, GameObject>();
        }

        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(SkillIcon), nameof(SkillIcon.Show));
        }

        [PatchPostfix]
        static void Postfix(ref SkillIcon __instance, Skill skill)
        {
            if (!config.enable) return;

            Transform icon = __instance.transform.Find("Skill Icon");
            //No need to do anything if the buttons have already been created
            if (icon.Find(OBJECT_NAME) != null) return;

            if (font == null)
            {
                TextMeshProUGUI reference = icon.transform.Find("Level Panel").Find("Level").GetComponent<TextMeshProUGUI>();
                font = reference.font;
            }
            if (fontMaterial == null)
            {
                TextMeshProUGUI reference = icon.transform.Find("Level Panel").Find("Level").GetComponent<TextMeshProUGUI>();
                fontMaterial = reference.fontMaterial;
            }

            GameObject newButtons = GameObject.Instantiate(buttonsPrefab);
            newButtons.name = OBJECT_NAME;

            Transform t = newButtons.transform;
            t.SetParent(icon);
            t.localPosition = Vector3.zero;
            t.localScale = Vector3.one;

            RectTransform rt = newButtons.GetComponent<RectTransform>();
            rt.anchoredPosition = Vector2.zero;

            Image i = newButtons.GetComponent<Image>();
            i.enabled = false; //Hide debugging panel

            List<Transform> buttons = t.Find("Layout").GetChildren();
            foreach (Transform b in buttons) {
                //Fix fonts
                TextMeshProUGUI text = b.Find("Text (TMP)").gameObject.GetComponent<TextMeshProUGUI>();
                text.font = font;
                text.fontMaterial = fontMaterial;
            }

            SkillPanel skillPanel = __instance.gameObject.GetComponent<SkillPanel>();
            SkillIcon sIcon = __instance;

            //Add button functionality
            buttons[0].GetComponent<Button>().onClick.AddListener(delegate() {
                ChangeSkillLevel(skill.Id, 1, skillPanel, sIcon);
            });
            buttons[1].GetComponent<Button>().onClick.AddListener(delegate () {
                ChangeSkillLevel(skill.Id, -1, skillPanel, sIcon);
            });

            upButtons[skill.Id] = buttons[0].gameObject;
            downButtons[skill.Id] = buttons[1].gameObject;

            UpdateButtonsVisibility();
        }

        private static void UpdateButtonsVisibility()
        {
            foreach (KeyValuePair<ESkillId, GameObject> up in upButtons)
            {
                if (up.Value == null) continue;

                bool enableButton = AdditionalSkillLevels.GetAvailableSkillPoints() > 0;

                if (ModUtils.GetPlayerProfile().Skills.TryGetSkill(up.Key, out Skill skill))
                {
                    if (skill.Level >= 51) enableButton = false;
                }

                up.Value.SetActive(enableButton);
            }

            foreach (KeyValuePair<ESkillId, GameObject> down in downButtons)
            {
                if (down.Value == null) continue;

                bool enableButton = config.enableDeallocation;

                if (ModUtils.GetPlayerProfile().Skills.TryGetSkill(down.Key, out Skill skill))
                {
                    if (skill.Level <= 0) enableButton = false;
                }

                down.Value.SetActive(enableButton);
            }
        }

        private static void ChangeSkillLevel(ESkillId skillId, float delta, SkillPanel panel, SkillIcon icon)
        {
            bool res = AdditionalSkillLevels.TryDeltaLevels(skillId, delta);
            if (res) {
                panel.OnSkillLevelChanged(); //Update visuals of the panel
                UpdateSkillLevel(icon);
                UpdateButtonsVisibility();
            }
        }

        private static void UpdateSkillLevel(SkillIcon icon)
        {
            // Get the private fields thanks to reflections
            FieldInfo levelPanelField = AccessTools.Field(typeof(SkillIcon), "_levelPanel");
            FieldInfo skillClassField = AccessTools.Field(typeof(SkillIcon), "_skill");

            if (levelPanelField != null && skillClassField != null)
            {
                SkillLevelPanel levelPanel = (SkillLevelPanel)levelPanelField.GetValue(icon);
                Skill skillClass = (Skill)skillClassField.GetValue(icon);

                if (levelPanel != null && skillClass != null)
                {
                    levelPanel.SetLevel(skillClass);
                }
            }
            else
            {
                Debug.LogError("Reflection failed: Could not find _levelPanel or _skill");
            }
        }

    }
}
