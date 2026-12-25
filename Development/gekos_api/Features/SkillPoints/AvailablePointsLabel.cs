using gekos_api.Game.Skills;
using TMPro;
using UnityEngine;

namespace gekos_api.Features.SkillPoints
{
    //Shows how many points are left at the top of the skills screen
    static class AvailablePointsLabel
    {
        private const string OBJECT_NAME = "Available Points Text";
        private static TextMeshProUGUI label;

        public static void Show(Transform progressPanel)
        {
            Transform existing = progressPanel.Find(OBJECT_NAME);
            label = existing != null ? existing.GetComponent<TextMeshProUGUI>() : Create(progressPanel);
            Refresh();
        }

        private static TextMeshProUGUI Create(Transform progressPanel)
        {
            Transform original = SkillScreenExtensions.SummaryText(progressPanel);

            GameObject copy = Object.Instantiate(original.gameObject);
            copy.name = OBJECT_NAME;
            copy.transform.SetParent(progressPanel);

            RectTransform rt = copy.GetComponent<RectTransform>();
            rt.position = new Vector3(original.position.x * 1.8f, original.position.y, rt.position.z);
            rt.localScale = Vector3.one;

            return copy.GetComponent<TextMeshProUGUI>();
        }

        public static void Refresh()
        {
            if (label == null) return;
            int points = SkillPointsState.AvailablePoints();
            string text = points > 0 ? $"<color=#85FF9E>{points}</color>" : $"{points}";
            label.text = $"<color=#949286>available points: </color> {text}";
        }
    }
}
