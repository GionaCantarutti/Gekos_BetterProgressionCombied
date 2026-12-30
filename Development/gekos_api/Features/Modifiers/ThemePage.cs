using EFT.UI;
using gekos_api.Game;
using gekos_api.Game.Modifiers;
using gekos_api.Helpers;
using System;
using System.Collections.Generic;
using System.Linq;

namespace gekos_api.Features.Modifiers
{
    //The page for picking the seasonal events and the weather season of a new character, or of one that has just prestiged. The server keeps the choice until the character is created
    static class ThemePage
    {
        private static EventsInfo info;
        private static readonly List<string> picked = new List<string>();
        private static string season = "";

        public static void Enable()
        {
            CreationStartedHook.Started += Started;
            Hooks.Enable(new CardsPageOpenedHook(), new CreationStartedHook());
        }

        private static void Started(EftAccountSideSelectionScreen screen)
        {
            CardsPage.RemoveFrom(screen);
            info = ConfigHandler.GetEvents();
            if (!info.enable) return;

            //After a prestige it starts with what the character had before
            picked.Clear();
            if (info.beforePrestige != null) picked.AddRange(info.beforePrestige);
            season = info.seasonBeforePrestige ?? "";
            Send();

            var sections = new List<PageSection>();
            if (info.events.Count > 0) sections.Add(Events());
            if (info.seasons.Count > 0) sections.Add(Seasons());
            //One alone doesn't need a title
            if (sections.Count == 1) sections[0].Title = null;

            string text = "It stays until your next prestige, where you can choose again.";
            if (info.events.Count > 0) text += " Raids have it right away, the hideout and other menus after restarting the game.";
            CardsPage.AddTo(screen, "CHOOSE YOUR PRESTIGE THEME", text, sections);
        }

        private static PageSection Events()
        {
            var cards = new List<PageCard>
            {
                new PageCard { Name = "None", Description = "Tarkov the way it usually is.", IsSelected = () => picked.Count == 0, Click = () => Pick(null) }
            };
            cards.AddRange(info.events.Select(e => new PageCard { Name = e.name, Description = e.description + ".", IsSelected = () => picked.Contains(e.id), Click = () => Pick(e.id) }));
            return new PageSection { Title = info.maxEvents == 1 ? "EVENT" : $"EVENTS (UP TO {info.maxEvents})", Columns = 2, CardHeight = 102, Cards = cards };
        }

        private static PageSection Seasons()
        {
            var cards = new List<PageCard> { new PageCard { Name = "As usual", IsSelected = () => season == "", Click = () => PickSeason("") } };
            cards.AddRange(info.seasons.Select(s => new PageCard { Name = s.name, IsSelected = () => season == s.id, Click = () => PickSeason(s.id) }));
            return new PageSection { Title = "SEASON IN RAIDS", Columns = 4, CardHeight = 50, Cards = cards };
        }

        private static void Send() => ConfigHandler.PickTheme(picked, season);

        private static void PickSeason(string id)
        {
            string before = season;
            season = id;
            try
            {
                Send();
            }
            catch (Exception e)
            {
                season = before;
                Plugin.LogSource.LogError($"Failed to pick a season: {e}");
            }
        }

        private static void Pick(string id)
        {
            List<string> before = picked.ToList();
            if (id == null) picked.Clear();
            else if (info.maxEvents == 1)
            {
                picked.Clear();
                picked.Add(id);
            }
            else if (!picked.Remove(id) && picked.Count < info.maxEvents) picked.Add(id);

            try
            {
                Send();
            }
            catch (Exception e)
            {
                //Shows what the character is really going to get
                picked.Clear();
                picked.AddRange(before);
                Plugin.LogSource.LogError($"Failed to pick a prestige theme: {e}");
            }
        }
    }
}
