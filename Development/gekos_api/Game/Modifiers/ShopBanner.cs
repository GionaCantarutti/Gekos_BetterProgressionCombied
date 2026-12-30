using EFT.UI;
using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace gekos_api.Game.Modifiers
{
    //A bar as wide as the whole list, which leads into the shop or back out of it
    class ShopBanner
    {
        private const float HEIGHT = 74;

        private static readonly Color GREEN = new Color(.52f, 1f, .62f);
        private static readonly Color DIM = new Color(.66f, .65f, .59f);

        private readonly RectTransform bar;
        private readonly TextMeshProUGUI points;

        public ShopBanner(Transform list, TextMeshProUGUI font, string title, string description, Color color, Action click)
        {
            Image back = Block(list, "GekosShopBanner", Color.white);
            back.raycastTarget = true;
            bar = back.rectTransform;
            var layout = bar.gameObject.AddComponent<LayoutElement>();
            layout.minHeight = layout.preferredHeight = HEIGHT;
            layout.flexibleWidth = 1;
            bar.sizeDelta = new Vector2(bar.sizeDelta.x, HEIGHT);

            var button = bar.gameObject.AddComponent<Button>();
            ColorBlock colors = button.colors;
            colors.normalColor = colors.selectedColor = color;
            colors.highlightedColor = Color.Lerp(color, GREEN, .18f);
            colors.pressedColor = Color.Lerp(color, Color.black, .3f);
            colors.fadeDuration = .12f;
            button.colors = colors;
            button.onClick.AddListener(click);

            Line("Top", new Vector2(0, 1), Vector2.one, new Vector2(0, -1), Vector2.zero, .35f);
            Line("Bottom", Vector2.zero, new Vector2(1, 0), Vector2.zero, new Vector2(0, 1), .35f);
            Line("Edge", Vector2.zero, new Vector2(0, 1), Vector2.zero, new Vector2(4, 0), 1);

            Label(font, "Title", title, 24, Color.white, TextAlignmentOptions.BottomLeft, 36, 24);
            Label(font, "Description", description, 16, DIM, TextAlignmentOptions.TopLeft, 12, 24);
            points = Label(font, "Points", "", 32, GREEN, TextAlignmentOptions.BottomRight, 32, 40);
            Label(font, "PointsText", "skill points left", 16, DIM, TextAlignmentOptions.TopRight, 12, 24);
        }

        public bool Exists => bar != null;

        public void Show(bool shown, bool atTheEnd, int available)
        {
            if (bar.gameObject.activeSelf != shown) bar.gameObject.SetActive(shown);
            if (!shown) return;

            int place = atTheEnd ? bar.parent.childCount - 1 : 0;
            if (bar.GetSiblingIndex() != place) bar.SetSiblingIndex(place);
            string text = available.ToString();
            if (points.text != text) points.text = text;
        }

        private void Line(string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax, float alpha)
        {
            RectTransform line = Block(bar, name, new Color(GREEN.r, GREEN.g, GREEN.b, alpha)).rectTransform;
            line.anchorMin = anchorMin;
            line.anchorMax = anchorMax;
            line.offsetMin = offsetMin;
            line.offsetMax = offsetMax;
        }

        private static Image Block(Transform parent, string name, Color color)
        {
            var image = new GameObject(name).AddComponent<Image>();
            image.transform.SetParent(parent, false);
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private TextMeshProUGUI Label(TextMeshProUGUI font, string name, string text, float size, Color color, TextAlignmentOptions alignment, float bottom, float height)
        {
            var label = new GameObject(name).AddComponent<TextMeshProUGUI>();
            label.transform.SetParent(bar, false);
            label.rectTransform.anchorMin = Vector2.zero;
            label.rectTransform.anchorMax = new Vector2(1, 0);
            label.rectTransform.offsetMin = new Vector2(26, bottom);
            label.rectTransform.offsetMax = new Vector2(-22, bottom + height);
            label.font = font.font;
            label.fontSize = size;
            label.color = color;
            label.alignment = alignment;
            label.enableWordWrapping = false;
            label.raycastTarget = false;
            label.text = text;
            return label;
        }
    }

    //Everything that this mod adds to the list on the Modifiers tab
    class ShopBanners
    {
        private readonly SeasonalPerksList list;
        private readonly ShopBanner open;
        private readonly ShopBanner close;
        private readonly ShopBanner closeAtTheEnd;

        public ShopBanners(SeasonalPerksList list, Action onOpen, Action onClose)
        {
            this.list = list;
            //What has all of the sections in it, because the shop hides the first one
            Transform content = list._commonPerksContainer;
            while (!list._negativePerksContainer.IsChildOf(content)) content = content.parent;

            TextMeshProUGUI font = list._personalPerkTemplate._name;
            var green = new Color(.11f, .2f, .14f, .95f);
            var gray = new Color(.12f, .14f, .14f, .95f);

            open = new ShopBanner(content, font, "BUY MORE MODIFIERS", "Spend skill points on new perks, or take on drawbacks to get more points", green, onOpen);
            close = new ShopBanner(content, font, "<  DONE BUYING", "Back to the modifiers you have", gray, onClose);
            closeAtTheEnd = new ShopBanner(content, font, "<  DONE BUYING", "Back to the modifiers you have", gray, onClose);
        }

        public bool BelongTo(SeasonalPerksList other) => list == other && open.Exists && close.Exists && closeAtTheEnd.Exists;

        public bool AreVisible => list != null && list.isActiveAndEnabled;

        //Has to be called now and then, because nothing tells when the editor of Seasonal Character opens or closes
        public void Show(bool isOpen, bool canOpen, int points)
        {
            //Only one of the two can be in use at a time
            Transform editor = list.transform.Find("SeasonalCharacterEditor");
            if (editor != null && editor.gameObject.activeSelf == isOpen) editor.gameObject.SetActive(!isOpen);
            Transform save = editor != null ? editor.Find("SeasonalCharacterSAVE") : null;
            bool isEditing = save != null && save.gameObject.activeInHierarchy;

            open.Show(canOpen && !isOpen && !isEditing, false, points);
            close.Show(isOpen, false, points);
            closeAtTheEnd.Show(isOpen, true, points);
        }

        public void ScrollToTop()
        {
            var scroll = list.GetComponentInChildren<ScrollRect>(true);
            if (scroll == null) scroll = list.GetComponentInParent<ScrollRect>(true);
            if (scroll == null) return;
            scroll.StopMovement();
            scroll.verticalNormalizedPosition = 1;
        }
    }
}
