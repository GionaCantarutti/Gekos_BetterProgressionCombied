using EFT;
using EFT.UI;
using gekos_api.Helpers;
using HarmonyLib;
using SPTushonka.Reflection.Il2Cpp;
using SPTushonka.Reflection.Patching;
using System;
using System.Collections.Generic;
using System.Reflection;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace gekos_api.Patches
{
    //The + and - buttons of one skill icon. Icons can get reused for a different skill, so the buttons
    //always act on whatever the icon is showing at the moment
    class SkillPointButtons : MonoBehaviour
    {
        private static readonly List<SkillPointButtons> instances = new List<SkillPointButtons>();

        private SkillIcon icon;
        private Skill skill;
        private GameObject up;
        private GameObject down;

        public SkillPointButtons(IntPtr pointer) : base(pointer) { }

        public void Setup(GameObject upButton, GameObject downButton)
        {
            up = upButton;
            down = downButton;
            up.GetComponent<Button>().onClick.AddListener(new Action(() => Change(SkillPointsState.TryAllocate)));
            down.GetComponent<Button>().onClick.AddListener(new Action(() => Change(SkillPointsState.TryDeallocate)));
            instances.Add(this);
        }

        public void Bind(SkillIcon shownBy, Skill shown)
        {
            icon = shownBy;
            skill = shown;
        }

        private void Change(Func<Skill, bool> change)
        {
            if (!change(skill)) return;

            RedrawIcon();
            UpdateAll();
            AvailableSkillPointsUI.UpdatePoints();
        }

        private void RedrawIcon()
        {
            //The detailed list view also has a panel next to the icon
            SkillPanel panel = icon.GetComponent<SkillPanel>();
            if (panel != null) panel.OnSkillLevelChanged();

            if (icon._levelPanel != null) icon._levelPanel.SetLevel(skill);

            RedrawProgress();
        }

        //The icon's own code has a copy of LevelExp in it that goes by the total level, but XP needs the native one
        public void RedrawProgress()
        {
            if (icon._progress != null)
            {
                float progress = (float)Math.Round(skill.LevelProgress * skill.LevelExp, 2);
                icon._progress.text = skill.IsEliteLevel
                    ? "<color=#c5c3b2>" + "maxed".Localized() + "</color>"
                    : $"<color=#c5c3b2><b>{progress}</b></color>/{skill.LevelExp}";
            }
        }

        public static void RedrawProgressOf(SkillLevelPanel panel)
        {
            foreach (SkillPointButtons buttons in instances)
            {
                if (buttons == null || buttons.icon == null || buttons.skill == null) continue;
                if (buttons.icon._levelPanel?.Pointer == panel.Pointer) buttons.RedrawProgress();
            }
        }

        //Spending or getting back a point changes what every other skill allows
        public static void UpdateAll()
        {
            instances.RemoveAll(i => i == null);
            foreach (SkillPointButtons buttons in instances)
            {
                if (buttons.skill == null) continue;
                buttons.up.SetActive(SkillPointsState.CanAllocate(buttons.skill));
                buttons.down.SetActive(SkillPointsState.CanDeallocate(buttons.skill));
            }
        }
    }

    //Setting the level is the last thing an icon does when its skill changes, right after writing the XP text
    class SkillIconProgress : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(SkillLevelPanel), nameof(SkillLevelPanel.SetLevel));
        }

        [PatchPostfix]
        static void Postfix(SkillLevelPanel __instance)
        {
            try
            {
                SkillPointButtons.RedrawProgressOf(__instance);
            }
            catch (Exception e)
            {
                Plugin.LogSource.LogError($"Failed to update the XP of a skill icon: {e}");
            }
        }
    }

    class SkillButtons : ModulePatch
    {
        private const string OBJECT_NAME = "skillpoint_buttons";

        private static GameObject buttonsPrefab;

        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(SkillIcon), nameof(SkillIcon.Show));
        }

        [PatchPostfix]
        static void Postfix(SkillIcon __instance, Skill skill)
        {
            //The game stops filling the skills list if showing one of the icons throws
            try
            {
                //The detailed view nests the icon in a child object, the grid view doesn't
                Transform host = __instance.transform.Find("Skill Icon");
                if (host == null) host = __instance.transform;

                Transform existing = host.Find(OBJECT_NAME);
                SkillPointButtons buttons = existing != null ? existing.GetComponent<SkillPointButtons>() : Create(host, __instance);

                buttons.Bind(__instance, skill);
                buttons.RedrawProgress();
                SkillPointButtons.UpdateAll();
            }
            catch (Exception e)
            {
                Plugin.LogSource.LogError($"Failed to add the skill point buttons: {e}");
            }
        }

        private static SkillPointButtons Create(Transform host, SkillIcon icon)
        {
            if (buttonsPrefab == null)
            {
                buttonsPrefab = ModUtils.LoadGameObject("skillsbutton.bundle", "Buttons Panel");
                buttonsPrefab.KeepLoaded();
            }

            GameObject newButtons = UnityEngine.Object.Instantiate(buttonsPrefab);
            newButtons.name = OBJECT_NAME;

            Transform t = newButtons.transform;
            t.SetParent(host);
            t.localPosition = Vector3.zero;
            t.localScale = Vector3.one;

            RectTransform rt = newButtons.GetComponent<RectTransform>();
            rt.anchoredPosition = Vector2.zero;

            Image i = newButtons.GetComponent<Image>();
            i.enabled = false; //Hide debugging panel

            //Keep the buttons out of the way of any automatic layout of the icon
            LayoutElement layout = newButtons.GetComponent<LayoutElement>();
            if (layout == null) layout = newButtons.AddComponent<LayoutElement>();
            layout.ignoreLayout = true;

            Transform buttonsLayout = t.Find("Layout");
            Transform[] buttons = { buttonsLayout.GetChild(0), buttonsLayout.GetChild(1) };

            //Fix fonts
            TextMeshProUGUI reference = icon._levelPanel != null ? icon._levelPanel._level : null;
            if (reference != null)
            {
                foreach (Transform b in buttons)
                {
                    TextMeshProUGUI text = b.Find("Text (TMP)").gameObject.GetComponent<TextMeshProUGUI>();
                    text.font = reference.font;
                    text.fontMaterial = reference.fontMaterial;
                }
            }

            SkillPointButtons component = newButtons.AddComponent<SkillPointButtons>();
            component.Setup(buttons[0].gameObject, buttons[1].gameObject);
            return component;
        }

    }
}
