using EFT;
using EFT.UI;
using gekos_api.Game.Skills;
using gekos_api.Helpers;
using SPTushonka.Reflection.Il2Cpp;
using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace gekos_api.Features.SkillPoints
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

            icon.RedrawLevel(skill);
            RedrawXp();
            UpdateAll();
            AvailablePointsLabel.Refresh();
        }

        public void RedrawXp() => icon.RedrawXp(skill);

        public static void RedrawXpOf(IntPtr levelPanel)
        {
            foreach (SkillPointButtons buttons in instances)
            {
                if (buttons == null || buttons.icon == null || buttons.skill == null) continue;
                if (buttons.icon.HasLevelPanel(levelPanel)) buttons.RedrawXp();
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

    static class SkillPointButtonsFactory
    {
        private const string OBJECT_NAME = "skillpoint_buttons";

        private static GameObject buttonsPrefab;

        public static void AddTo(SkillIcon icon, Skill skill)
        {
            Transform host = icon.IconArea();

            Transform existing = host.Find(OBJECT_NAME);
            SkillPointButtons buttons = existing != null ? existing.GetComponent<SkillPointButtons>() : Create(host, icon);

            buttons.Bind(icon, skill);
            buttons.RedrawXp();
            SkillPointButtons.UpdateAll();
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
            TextMeshProUGUI reference = icon.LevelText();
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
