using EFT;
using EFT.UI;
using System.Collections.Generic;

namespace gekos_api.Game.Trading
{
    //The game only asks which traders repair and insure when it starts
    static class TraderServices
    {
        public static void Set(Dictionary<string, (bool repairs, bool insures)> services)
        {
            var traders = ItemUiContext.Instance.Session?.TryCast<ClientBackendSession>()?._traders;
            if (traders == null) return;

            foreach (var trader in traders)
            {
                if (!services.TryGetValue(trader.Id, out var does)) continue;
                if (trader.Settings?.Repair != null) trader.Settings.Repair.Availability = does.repairs;
                if (trader.Settings?.Insurance != null) trader.Settings.Insurance.Availability = does.insures;
            }
        }
    }
}
