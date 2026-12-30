using EFT.UI;
using gekos_api.Game;
using gekos_api.Game.Modifiers;
using gekos_api.Helpers;
using System.Collections.Generic;

namespace gekos_api.Features.Modifiers
{
    //The page for picking modifiers while creating a character
    static class CreationPage
    {
        private const string NOT_LATER = "\n<color=#b8a878>Can't be bought later on</color>";

        private static ModifiersInfo info;

        public static void Enable()
        {
            info = ConfigHandler.GetModifiers();
            if (!info.enable) return;

            CreationPageShownHook.Shown += Shown;
            Hooks.Enable(new CreationPageShownHook());

            if (info.versionOrder.Count > 0) SeasonalCharacterClient.PickVersions(info.versionOrder);

            if (info.freePoints > 0)
            {
                CreationPointsHook.FreePoints = info.freePoints;
                Hooks.Enable(new CreationPointsHook());
            }
        }

        private static void Shown(SeasonalPersonalPerksState page)
        {
            if (info.freePoints > 0) page.ShowPoints();

            var hidden = new HashSet<string>(info.notPickable);
            var notLater = new HashSet<string>(info.notLater);
            foreach (SeasonalPersonalPerkView card in page.Cards())
            {
                string id = card.ModifierId();
                if (hidden.Contains(id)) card.gameObject.SetActive(false);
                else if (info.buying && SeasonalCharacterClient.IsConnected && notLater.Contains(id)) card.AddToDescription(NOT_LATER);
            }
        }
    }
}
