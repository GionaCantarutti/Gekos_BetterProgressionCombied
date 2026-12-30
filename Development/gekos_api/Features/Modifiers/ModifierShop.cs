using EFT;
using EFT.UI;
using gekos_api.Features.SkillPoints;
using gekos_api.Game;
using gekos_api.Game.Modifiers;
using gekos_api.Game.Trading;
using gekos_api.Helpers;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;

namespace gekos_api.Features.Modifiers
{
    //Buying modifiers with skill points, on the Modifiers tab of the skills screen
    static class ModifierShop
    {
        private static ModifiersList list;
        private static ShopBanners banners;
        private static bool isPmc;
        private static bool isOpen;

        public static void Enable()
        {
            SeasonalCharacterClient.Connect();
            ModifiersListShownHook.Shown += ListShown;
            ModifierClickedHook.Clicked += Clicked;
            Hooks.Enable(new ModifiersListShownHook(), new ModifierClickedHook());
        }

        public static bool IsAvailable => SeasonalCharacterClient.IsConnected && CharacterModifiers.Info.buying && !Characters.InRaid;

        //If there's something to choose from
        public static bool HasOffers => IsAvailable && CharacterModifiers.Info.offers.Count > 0;

        private static bool HasSomethingToUndo => IsAvailable && CharacterModifiers.Info.undoing && CharacterModifiers.Info.bought.Count > 0;

        //The Modifiers tab was opened, which always starts with what the character has
        private static void ListShown(SeasonalPerksList shown, Profile profile)
        {
            bool wasOpen = isOpen;
            isOpen = false;
            list = new ModifiersList(shown);
            if (wasOpen) list.Restore();

            //In a Scav raid it's the Scav's screen
            isPmc = profile != null && PmcSkills.Current?.Profile.Id == profile.Id;
            if (banners == null || !banners.BelongTo(shown)) banners = new ShopBanners(shown, () => Try(Open), () => Try(Close));
            ShowBanners();
        }

        private static void ShowBanners() => banners.Show(isOpen, isPmc && (HasOffers || HasSomethingToUndo), SkillPointsState.AvailablePoints());

        public static void Refresh()
        {
            if (banners == null) return;
            try
            {
                if (banners.AreVisible) ShowBanners();
            }
            catch (Exception e)
            {
                banners = null; //Comes back when the tab is opened again
                Plugin.LogSource.LogError($"Failed to update the buttons for buying modifiers: {e}");
            }
        }

        private static void Try(Action action)
        {
            try
            {
                action();
            }
            catch (Exception e)
            {
                Plugin.LogSource.LogError($"Failed to switch between buying modifiers and the ones of the character: {e}");
            }
        }

        private static void Open()
        {
            isOpen = true;
            Redraw();
            banners.ScrollToTop();
        }

        private static void Close()
        {
            isOpen = false;
            list.Restore();
            ShowBanners();
            banners.ScrollToTop();
        }

        private static void Redraw()
        {
            int points = SkillPointsState.AvailablePoints();
            var cards = CharacterModifiers.Info.offers.ToDictionary(offer => offer.id, offer => new ModifierCard { Price = offer.price, CanAfford = offer.price <= points });
            if (CharacterModifiers.Info.undoing)
            {
                foreach (KeyValuePair<string, int> bought in CharacterModifiers.Info.bought)
                {
                    cards[bought.Key] = new ModifierCard { IsBought = true };
                }
            }

            list.ShowOnly(PmcSkills.Current.Profile.Perks, cards);
            ShowBanners();
        }

        private static string Points(int points) => points == 1 ? "1 skill point" : $"{points} skill points";

        private static void Clicked(SeasonalPersonalPerkView card)
        {
            if (!isOpen || !list.Has(card)) return;

            string id = card.ModifierId();
            string name = ModifiersList.NameOf(id);
            if (CharacterModifiers.Info.bought.TryGetValue(id, out int paid) && CharacterModifiers.Info.undoing)
            {
                string question = paid >= 0 ? $"Remove {name} and get {Points(paid)} back?" : $"Remove {name} by giving back {Points(-paid)}?";
                Windows.Ask(question, "Remove modifier", () => Send("undo", id, 0));
                return;
            }

            ModifierOffer offer = CharacterModifiers.Info.offers.FirstOrDefault(o => o.id == id);
            if (offer == null) return;
            if (offer.price > SkillPointsState.AvailablePoints())
            {
                Windows.Tell($"{name} costs {Points(offer.price)}, and you have {Points(SkillPointsState.AvailablePoints())}.", "Not enough skill points");
                return;
            }

            string text = offer.price > 0 ? $"Buy {name} for {Points(offer.price)}?"
                : offer.price < 0 ? $"Take {name} and get {Points(-offer.price)}?"
                : $"Take {name}?";
            //Without undoing that's nothing special about this modifier
            if (CharacterModifiers.Info.undoing && !offer.canUndo) text += "\n\nUnlike others, this one can't be removed again.";
            Windows.Ask(text, "Buy modifier", () => Send("buy", id, offer.price));
        }

        private static void Send(string action, string id, int price)
        {
            string problem;
            try
            {
                JsonObject reply = ConfigHandler.ChangeModifier(action, id, price, SkillPointsState.AvailablePoints());
                problem = (string)reply["error"];
                if (problem == null)
                {
                    Apply(reply);
                    return;
                }
            }
            catch (Exception e)
            {
                Plugin.LogSource.LogError($"Failed to {action} a modifier: {e}");
                problem = "Something went wrong, BepInEx/LogOutput.log has the details. Restart the game before you continue playing.";
            }
            Windows.Tell(problem, "Modifiers");
        }

        //The server has changed the character it saves. The game has a copy of its own that needs the same changes
        private static void Apply(JsonObject reply)
        {
            Profile profile = PmcSkills.Current.Profile;
            SeasonalCharacterClient.Apply(profile, reply);
            TraderServices.Set(reply["traders"].AsObject().ToDictionary(t => t.Key, t => ((bool)t.Value["repairs"], (bool)t.Value["insures"])));

            SkillPointsState.ModifiersChanged();
            PmcSkills.RecalculateBonuses();
            SkillPointButtons.UpdateAll();
            PointsNumbers.Refresh();
            Redraw();
        }
    }
}
