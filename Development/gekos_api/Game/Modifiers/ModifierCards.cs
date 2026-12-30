using EFT;
using EFT.SeasonalPerks;
using EFT.UI;
using gekos_api.Game.Skills;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Il2CppList = Il2CppSystem.Collections.Generic;

namespace gekos_api.Game.Modifiers
{
    class ModifierCard
    {
        //Negative if it gives points instead
        public int Price;
        public bool IsBought;
        public bool CanAfford;
    }

    //The cards of the Modifiers tab
    class ModifiersList
    {
        private readonly SeasonalPerksList list;

        public ModifiersList(SeasonalPerksList list)
        {
            this.list = list;
        }

        public static string NameOf(string id) => $"{id} name".Localized();

        public bool Has(SeasonalPersonalPerkView card) => list != null && card.transform.IsChildOf(list.transform);

        //Back to the modifiers that the character has
        public void Restore()
        {
            foreach (SeasonalPersonalPerkView card in Cards())
            {
                card.gameObject.SetActive(true);
                card.HidePrice();
            }
            list.Refresh();
        }

        public void ShowOnly(PerkManager perks, Dictionary<string, ModifierCard> wanted)
        {
            SeasonalPerksList.SetSectionActive(list._commonPerksGO, list._commonPerksContainer, false);

            //The list only has cards for what the character has
            var bought = new Il2CppList.List<PersonalPerk>();
            var known = new Dictionary<string, PersonalPerk>();
            foreach (PersonalPerk perk in perks._allPersonalPerks)
            {
                string id = perk.Id.ToString();
                if (!wanted.TryGetValue(id, out ModifierCard card)) continue;
                known[id] = perk;
                if (card.IsBought) bought.Add(perk);
                list.ShowPersonalPerk(perk);
            }
            var selected = bought.Cast<Il2CppList.IReadOnlyCollection<PersonalPerk>>();

            foreach (SeasonalPersonalPerkView view in Cards())
            {
                string id = view.ModifierId();
                bool shown = id != null && known.ContainsKey(id);
                view.gameObject.SetActive(shown);
                if (!shown) continue;

                view.Show(known[id], selected, list._imageLoader, false);
                view.ShowPrice(wanted[id]);
            }

            ShowSection(list._positivePerksGO, list._positivePerksContainer);
            ShowSection(list._negativePerksGO, list._negativePerksContainer);
        }

        private List<SeasonalPersonalPerkView> Cards()
        {
            return list._negativePerksContainer.GetComponentsInChildren<SeasonalPersonalPerkView>(true)
                .Concat(list._positivePerksContainer.GetComponentsInChildren<SeasonalPersonalPerkView>(true))
                .Where(card => card._perk != null).ToList();
        }

        //Hides the title of a section together with its last card
        private static void ShowSection(GameObject section, Transform container)
        {
            bool any = container.GetComponentsInChildren<SeasonalPersonalPerkView>(true).Any(card => card.gameObject.activeSelf);
            SeasonalPerksList.SetSectionActive(section, container, any);
        }
    }

    static class ModifierCardExtensions
    {
        public static string ModifierId(this SeasonalPersonalPerkView card) => card._perk?.Id.ToString();

        //In the bottom right corner. The modifier points next to the name would only be confusing while buying
        public static void ShowPrice(this SeasonalPersonalPerkView view, ModifierCard card)
        {
            view._points.text = "";
            SetCheckboxes(view, 0); //A click on the card buys it, there's nothing to tick
            Transform existing = view.transform.Find(PRICE);
            TextMeshProUGUI label = existing != null ? existing.GetComponent<TextMeshProUGUI>() : CreatePrice(view);

            label.gameObject.SetActive(true);
            label.transform.SetAsLastSibling();
            label.text = card.IsBought ? "BOUGHT" : card.Price < 0 ? $"+{-card.Price}" : card.Price.ToString();
            label.color = card.IsBought ? BOUGHT : card.Price < 0 ? GAIN : card.CanAfford ? Color.white : TOO_EXPENSIVE;
            label.fontSize = card.IsBought ? 20 : 34;
        }

        public static void HidePrice(this SeasonalPersonalPerkView view)
        {
            view.transform.Find(PRICE)?.gameObject.SetActive(false);
            SetCheckboxes(view, 1);
        }

        //The game keeps turning the right one on and off by itself, so it stays that way but can't be seen
        private static void SetCheckboxes(SeasonalPersonalPerkView view, float alpha)
        {
            foreach (GameObject checkbox in new[] { view._selectedStatusObject, view._notSelectedStatusObject })
            {
                if (checkbox == null) continue;
                var group = checkbox.GetComponent<CanvasGroup>();
                if (group == null) group = checkbox.AddComponent<CanvasGroup>();
                group.alpha = alpha;
            }
        }

        private const string PRICE = "GekosPrice";
        private static readonly Color BOUGHT = new Color(.6f, .6f, .6f);
        private static readonly Color GAIN = new Color(.52f, 1f, .62f);
        private static readonly Color TOO_EXPENSIVE = new Color(.9f, .2f, .2f);

        private static TextMeshProUGUI CreatePrice(SeasonalPersonalPerkView view)
        {
            var label = UnityEngine.Object.Instantiate(view._name.gameObject).GetComponent<TextMeshProUGUI>();
            label.name = PRICE;
            label.transform.SetParent(view.transform, false);
            LayoutElement layout = label.GetComponent<LayoutElement>();
            if (layout == null) layout = label.gameObject.AddComponent<LayoutElement>();
            layout.ignoreLayout = true;
            label.rectTransform.anchorMin = label.rectTransform.anchorMax = label.rectTransform.pivot = new Vector2(1, 0);
            label.rectTransform.sizeDelta = new Vector2(160, 40);
            label.rectTransform.anchoredPosition = new Vector2(-16, 6);
            label.enableAutoSizing = false;
            label.enableWordWrapping = false;
            label.alignment = TextAlignmentOptions.BottomRight;
            label.raycastTarget = false;
            return label;
        }

        //The game writes the whole description again each time it shows the card
        public static void AddToDescription(this SeasonalPersonalPerkView card, string text)
        {
            if (card._description == null || card._description.text.Contains(text)) return;
            card._description.text += text;
        }

        public static IEnumerable<SeasonalPersonalPerkView> Cards(this SeasonalPersonalPerksState page)
        {
            var cards = new List<SeasonalPersonalPerkView>();
            if (page._perkViewIndex == null) return cards;
            foreach (var entry in page._perkViewIndex)
            {
                if (entry.Value != null && entry.Value._perk != null) cards.Add(entry.Value);
            }
            return cards;
        }

        //Makes the page go by its points balance, in case it was changed after the page already did
        public static void ShowPoints(this SeasonalPersonalPerksState page)
        {
            int balance = page._pointsBalance;
            if (page.StateReady != balance >= 0) page.StateReady = balance >= 0;

            TextMeshProUGUI label = page._points;
            if (label == null || string.IsNullOrEmpty(label.text)) return;
            //The number, but not the ones in tags such as <color=#123456>
            label.text = Regex.Replace(label.text, @"(<[^>]*>)|[+-]?\d+", match => match.Groups[1].Success ? match.Value : balance.ToString());
            label.color = balance < 0 ? SeasonalPersonalPerksState.BadColor : SeasonalPersonalPerksState.GoodColor;
        }
    }
}
