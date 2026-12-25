using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Utils;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace GekosBetterProgression
{
    [Injectable]
    public class Router(JsonUtil jsonUtil, Callbacks callbacks) : StaticRouter(jsonUtil, [
            new RouteAction<EmptyRequestData>(
                "/server-config-router/skillpoints", async (_, _, _, _, _) => await callbacks.HandleGetSkillPointConfig()
            ),
            new RouteAction<EmptyRequestData>(
                "/server-config-router/skillsconfig", async (_, _, _, _, _) => await callbacks.HandleGetSkillsConfig()
            ),
            new RouteAction<EmptyRequestData>(
                "/server-config-router/athletics", async (_, _, _, _, _) => await callbacks.HandleGetAthleticsConfig()
            ),
            new RouteAction<EmptyRequestData>(
                "/server-config-router/misc", async (_, _, _, _, _) => await callbacks.HandleGetMiscConfig()
            ),
            new RouteAction<EmptyRequestData>(
                "/server-config-router/settingspage", async (_, _, _, _, _) => await callbacks.HandleGetSettingsPage()
            )
        ])
    { }

    [Injectable]
    public class Callbacks(JsonUtil jsonUtil, HttpResponseUtil httpResponseUtil, Context context, Web.LocalAddress localAddress)
    {
        public ValueTask<string> HandleGetSkillPointConfig()
        {
            var skillChanges = context.config.skillChanges;
            var pointsSystem = skillChanges.skillPointsSystem with
            {
                enable = skillChanges.enable && skillChanges.skillPointsSystem.enable
            };

            return new ValueTask<string>(jsonUtil.Serialize(pointsSystem));
        }

        public ValueTask<string> HandleGetSkillsConfig()
        {
            var skillChanges = context.config.skillChanges;
            var multipliers = skillChanges.customMultipliers;

            //When the whole module is off the client gets values that change nothing
            var response = new SkillsConfigResponse(
                skillChanges.enable,
                skillChanges.enable ? multipliers.globalXPMultiplier : 1,
                skillChanges.enable ? multipliers.skillXPMultipliers : new(),
                skillChanges.enable ? multipliers.skillBuffMultipliers : new()
            );

            return new ValueTask<string>(jsonUtil.Serialize(response));
        }

        public ValueTask<string> HandleGetAthleticsConfig()
        {
            var athletics = context.config.skillChanges.athletics with { enable = Changes.AthleticsChanges.IsEnabled(context.config) };

            return new ValueTask<string>(jsonUtil.Serialize(athletics));
        }

        public ValueTask<string> HandleGetSettingsPage()
        {
            return new ValueTask<string>(jsonUtil.Serialize(new SettingsPageResponse(Web.SettingsUi.PAGE, localAddress.Port)));
        }

        public ValueTask<string> HandleGetMiscConfig()
        {
            var refChanges = context.config.refChanges;

            var response = new MiscConfigResponse(
                context.config.misc.disableScavRaids,
                new RefDogtags(
                    Changes.RefChanges.REF_TRADER_ID,
                    refChanges.enable ? refChanges.dogtagPriceMultiplier : 1,
                    Utils.GetDogtagsList(context).Select(id => id.ToString()).ToList()
                )
            );

            return new ValueTask<string>(jsonUtil.Serialize(response));
        }
    }

    //localPort is only reachable from the PC the server runs on
    public record SettingsPageResponse(string path, int localPort);

    public record MiscConfigResponse(bool disableScavRaids, RefDogtags refDogtags);

    public record RefDogtags(string traderId, double priceMultiplier, List<string> dogtags);

    public record SkillsConfigResponse(
        bool enable,
        double globalXPMultiplier,
        Dictionary<string, double> skillXPMultipliers,
        Dictionary<string, double> skillBuffMultipliers
    );
}
