using EFT.UI;
using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace gekos_api.Game.Modifiers
{
    static class Windows
    {
        public static void Ask(string text, string title, Action yes) => Show(text, title, yes, new Action(() => { }));

        public static void Tell(string text, string title) => Show(text, title, () => { }, null);

        private static void Show(string text, string title, Action accept, Action cancel)
        {
            Il2CppSystem.Action onCancel = cancel == null ? null : cancel;
            ItemUiContext.Instance.ShowMessageWindow(text, accept, onCancel, title, 0f, true, TextAlignmentOptions.Center, true, false);
        }
    }

    static class NumberExtensions
    {
        private const string OBJECT_NAME = "Gekos Number";

        //On the right end, but inside
        public static void ShowNumber(this Component on, int number, float distanceToEdge, bool glows)
        {
            if (on == null) return;
            Transform existing = on.transform.Find(OBJECT_NAME);
            if (existing == null)
            {
                if (number <= 0) return;
                existing = Create(on.transform, distanceToEdge);
                if (existing == null) return;
                if (glows) Glow.AddTo(existing);
            }
            existing.gameObject.SetActive(number > 0);
            if (number <= 0) return;

            var text = existing.GetComponentInChildren<TextMeshProUGUI>(true);
            string shown = number.ToString();
            if (text.text == shown) return;
            text.text = shown;
            existing.Cast<RectTransform>().sizeDelta = new Vector2(Mathf.Max(20, 12 + 8 * shown.Length), 20);
        }

        private static Transform Create(Transform parent, float distanceToEdge)
        {
            var reference = parent.GetComponentInChildren<TextMeshProUGUI>(true);
            if (reference == null) return null;

            var back = new GameObject(OBJECT_NAME).AddComponent<Image>();
            back.transform.SetParent(parent, false);
            back.color = new Color(.2f, .55f, .27f);
            back.raycastTarget = false;
            back.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            RectTransform rect = back.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1, .5f);
            rect.anchoredPosition = new Vector2(-distanceToEdge, 0);

            var text = new GameObject("Text").AddComponent<TextMeshProUGUI>();
            text.transform.SetParent(rect, false);
            text.rectTransform.anchorMin = Vector2.zero;
            text.rectTransform.anchorMax = Vector2.one;
            text.rectTransform.offsetMin = text.rectTransform.offsetMax = Vector2.zero;
            text.font = reference.font;
            text.fontSize = 14;
            text.color = Color.white;
            text.alignment = TextAlignmentOptions.Center;
            text.enableWordWrapping = false;
            text.raycastTarget = false;
            return rect;
        }
    }
}
