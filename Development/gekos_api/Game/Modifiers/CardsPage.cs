using EFT.UI;
using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Il2CppList = Il2CppSystem.Collections.Generic;
using Object = UnityEngine.Object;

namespace gekos_api.Game.Modifiers
{
    class PageCard
    {
        public string Name;
        public string Description = "";
        public Func<bool> IsSelected;
        public Action Click;
    }

    class PageSection
    {
        public string Title;
        public int Columns;
        public float CardHeight;
        public List<PageCard> Cards;
    }

    //A page of character creation with a card for each choice. It's a copy of the page with the modifiers that everyone gets, so the game opens, fades and closes it like its own
    class CardsPage
    {
        private const string OBJECT_NAME = "GekosCardsPage";
        //Seasonal Character writes the names of the seasons on every copy of the page
        private const string FOREIGN_TITLE = "SeasonalCharacterTitle";

        private const float WIDTH = 1578;
        private const float GAP = 12;
        private const float TITLE_HEIGHT = 34;
        private const float SECTION_GAP = 14;

        private static readonly Color TEXT = new Color(.77f, .76f, .7f);
        private static readonly Color SELECTED = new Color(.52f, 1f, .62f);

        private readonly SeasonalCommonPerksState page;
        private readonly string title;
        private readonly string description;
        private readonly List<(PageCard card, RectTransform rect)> cards = new List<(PageCard, RectTransform)>();

        private static CardsPage current;

        public static bool IsOne(SeasonalCommonPerksState page) => page.name == OBJECT_NAME;

        //Comes right after the page with the name and the face
        public static void AddTo(EftAccountSideSelectionScreen screen, string title, string description, List<PageSection> sections)
        {
            RemoveFrom(screen);
            int position = screen._registeredStates.IndexOf(screen._headSelectionState) + 1;
            if (position <= 0) throw new Exception("character creation has other pages than expected");

            current = new CardsPage(screen, title, description, sections);
            screen._registeredStates.Insert(position, current.page);
            screen.UI.AddDisposable<EftScreenState>(current.page);
        }

        //The screen can be used more than once without restarting the game
        public static void RemoveFrom(EftAccountSideSelectionScreen screen)
        {
            if (current == null) return;
            if (current.page != null)
            {
                screen._registeredStates?.Remove(current.page);
                current.page.name += " (old)";
                current.page.gameObject.SetActive(false);
                Object.Destroy(current.page.gameObject);
            }
            current = null;
        }

        //The page is opening. Other mods may have written something on it by now
        public static void Opened()
        {
            if (current?.page == null) return;
            current.WriteTexts();
            current.Refresh();
        }

        private CardsPage(EftAccountSideSelectionScreen screen, string title, string description, List<PageSection> sections)
        {
            this.title = title;
            this.description = description;

            SeasonalCommonPerksState model = screen._seasonalCommonPerksState ?? throw new Exception("there's no page to copy");
            page = Object.Instantiate(model.gameObject, model.transform.parent, false).GetComponent<SeasonalCommonPerksState>();
            page.name = OBJECT_NAME;
            page._perkViews = new Il2CppList.List<SeasonalCommonPerkView>();
            //The game starts and stops the video of the season on it, so it has to be there
            if (page._videoPlayer != null) SetAlpha(page._videoPlayer.gameObject, 0);

            RectTransform box = page._perksContainer.Cast<RectTransform>();
            Clear(box);
            float y = 0;
            foreach (PageSection section in sections) y = AddSection(screen, box, section, y);
            box.sizeDelta = new Vector2(box.sizeDelta.x, y);

            WriteTexts();
            Refresh();
        }

        private void WriteTexts()
        {
            page._title.text = title;
            page._description.text = description;
            for (int i = 0; i < page.transform.childCount; i++)
            {
                Transform child = page.transform.GetChild(i);
                if (child.name.StartsWith(FOREIGN_TITLE)) child.gameObject.SetActive(false);
            }
        }

        //Removes the copied modifiers, and the layout that would move the cards around
        private void Clear(RectTransform box)
        {
            for (int i = box.childCount - 1; i >= 0; i--)
            {
                Transform child = box.GetChild(i);
                if (child == page._perkTemplate.transform) child.gameObject.SetActive(false);
                else Object.Destroy(child.gameObject);
            }
            var layout = box.GetComponent<LayoutGroup>();
            if (layout != null) layout.enabled = false;
            var fitter = box.GetComponent<ContentSizeFitter>();
            if (fitter != null) fitter.enabled = false;
        }

        //Returns where the next one starts
        private float AddSection(EftAccountSideSelectionScreen screen, RectTransform box, PageSection section, float y)
        {
            if (section.Title != null)
            {
                var title = new GameObject("GekosTitle").AddComponent<RectTransform>();
                title.SetParent(box, false);
                Place(title, 0, y, WIDTH, TITLE_HEIGHT);
                Label(page._perkTemplate._name, title, "Name", section.Title, 20, 2, TITLE_HEIGHT, false, 4);
                y += TITLE_HEIGHT;
            }

            float width = (WIDTH - (section.Columns - 1) * GAP) / section.Columns;
            for (int i = 0; i < section.Cards.Count; i++)
            {
                float x = (i % section.Columns + .5f) * (width + GAP) - (WIDTH + GAP) / 2;
                AddCard(screen, box, section.Cards[i], x, y + i / section.Columns * (section.CardHeight + GAP), width, section.CardHeight);
            }
            int rows = (section.Cards.Count + section.Columns - 1) / section.Columns;
            return y + rows * (section.CardHeight + GAP) + SECTION_GAP;
        }

        private static void Place(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, 1);
            rect.sizeDelta = new Vector2(width, height);
            rect.anchoredPosition = new Vector2(x, -y);
        }

        private void AddCard(EftAccountSideSelectionScreen screen, RectTransform box, PageCard card, float x, float y, float width, float height)
        {
            RectTransform rect = EmptyCard(box);
            Place(rect, x, y, width, height);

            Label(page._perkTemplate._name, rect, "Name", card.Name.ToUpperInvariant(), 24, 11, 32, false);
            if (card.Description != "") Label(page._perkTemplate._description, rect, "Description", card.Description, 18, 45, height - 46, true);

            var edge = new GameObject("Edge").AddComponent<Image>();
            edge.transform.SetParent(rect, false);
            edge.color = SELECTED;
            edge.raycastTarget = false;
            edge.rectTransform.anchorMin = Vector2.zero;
            edge.rectTransform.anchorMax = new Vector2(0, 1);
            edge.rectTransform.offsetMin = Vector2.zero;
            edge.rectTransform.offsetMax = new Vector2(5, 0);

            SeasonalPersonalPerkView checkbox = screen._seasonalPersonalPerksState?._perkTemplate;
            if (checkbox != null)
            {
                CopyCheckbox(checkbox._selectedStatusObject, rect, "On");
                CopyCheckbox(checkbox._notSelectedStatusObject, rect, "Off");
            }

            //Lies on top of everything, so that the whole card can be clicked
            var surface = new GameObject("Click").AddComponent<Image>();
            surface.transform.SetParent(rect, false);
            surface.color = Color.clear;
            Stretch(surface.rectTransform);
            var button = surface.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            Action click = () =>
            {
                try
                {
                    card.Click();
                    Refresh();
                }
                catch (Exception e)
                {
                    Hooks.Failed("pick a card", e);
                }
            };
            button.onClick.AddListener(click);

            cards.Add((card, rect));
        }

        //Only the background of a modifier
        private RectTransform EmptyCard(RectTransform box)
        {
            GameObject card = Object.Instantiate(page._perkTemplate.gameObject, box, false);
            card.name = "GekosCard";
            foreach (string part in new[] { "Icon", "Info" })
            {
                Transform child = card.transform.Find(part);
                if (child != null) Object.DestroyImmediate(child.gameObject);
            }
            Object.DestroyImmediate(card.GetComponent<SeasonalCommonPerkView>());
            var fitter = card.GetComponent<ContentSizeFitter>();
            if (fitter != null) Object.DestroyImmediate(fitter);
            var layout = card.GetComponent<LayoutGroup>();
            if (layout != null) Object.DestroyImmediate(layout);

            Transform background = card.transform.Find("Background");
            if (background != null) Stretch(background.Cast<RectTransform>());
            card.SetActive(true);
            return card.GetComponent<RectTransform>();
        }

        private static void Label(TextMeshProUGUI model, RectTransform parent, string name, string text, float size, float top, float height, bool wrap, float side = 24)
        {
            var label = Object.Instantiate(model.gameObject).GetComponent<TextMeshProUGUI>();
            label.name = name;
            label.transform.SetParent(parent, false);
            label.rectTransform.anchorMin = new Vector2(0, 1);
            label.rectTransform.anchorMax = Vector2.one;
            label.rectTransform.pivot = new Vector2(.5f, 1);
            label.rectTransform.offsetMin = new Vector2(side, -top - height);
            label.rectTransform.offsetMax = new Vector2(-side, -top);
            label.enableAutoSizing = false;
            label.enableWordWrapping = wrap;
            label.fontSize = size;
            label.color = TEXT;
            label.alignment = TextAlignmentOptions.TopLeft;
            label.margin = Vector4.zero;
            label.raycastTarget = false;
            label.text = text;
        }

        private static void CopyCheckbox(GameObject source, RectTransform parent, string name)
        {
            GameObject copy = Object.Instantiate(source, parent, false);
            copy.name = name;
            var rect = copy.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one;
            rect.anchoredPosition = new Vector2(-10, -10);
        }

        private void Refresh()
        {
            foreach ((PageCard card, RectTransform rect) in cards)
            {
                bool selected = card.IsSelected();
                rect.Find("Edge").gameObject.SetActive(selected);
                rect.Find("Name").GetComponent<TextMeshProUGUI>().color = selected ? SELECTED : Color.white;
                rect.Find("On")?.gameObject.SetActive(selected);
                rect.Find("Off")?.gameObject.SetActive(!selected);
                Transform background = rect.Find("Background");
                if (background != null) SetAlpha(background.gameObject, selected ? 1 : .55f);
            }
        }

        private static void SetAlpha(GameObject target, float alpha)
        {
            var group = target.GetComponent<CanvasGroup>();
            if (group == null) group = target.AddComponent<CanvasGroup>();
            group.alpha = alpha;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }
    }
}
