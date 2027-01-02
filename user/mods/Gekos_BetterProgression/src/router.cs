using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Utils;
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
            new RouteAction<AllocatedPointsRequest>(
                "/gekos-better-progression/skillpoints/allocated", async (_, request, session, _, _) => await callbacks.HandleSetAllocatedPoints(request, session)
            ),
            new RouteAction<EmptyRequestData>(
                "/server-config-router/athletics", async (_, _, _, _, _) => await callbacks.HandleGetAthleticsConfig()
            ),
            new RouteAction<EmptyRequestData>(
                "/server-config-router/misc", async (_, _, _, _, _) => await callbacks.HandleGetMiscConfig()
            ),
            new RouteAction<EmptyRequestData>(
                "/server-config-router/settingspage", async (_, _, _, _, _) => await callbacks.HandleGetSettingsPage()
            ),
            new RouteAction<EmptyRequestData>(
                "/gekos-better-progression/modifiers", async (_, _, session, _, _) => await callbacks.HandleGetModifiers(session)
            ),
            new RouteAction<ModifierRequest>(
                "/gekos-better-progression/modifiers/buy", async (_, request, session, _, _) => await callbacks.HandleBuyModifier(request, session)
            ),
            new RouteAction<ModifierRequest>(
                "/gekos-better-progression/modifiers/undo", async (_, request, session, _, _) => await callbacks.HandleUndoModifier(request, session)
            ),
            new RouteAction<EmptyRequestData>(
                "/gekos-better-progression/events", async (_, _, session, _, _) => await callbacks.HandleGetEvents(session)
            ),
            new RouteAction<EventsRequest>(
                "/gekos-better-progression/events/new-character", async (_, request, session, _, _) => await callbacks.HandlePickEvents(request, session)
            )
        ])
    { }

    [Injectable]
    public class Callbacks(JsonUtil jsonUtil, HttpResponseUtil httpResponseUtil, Context context, Web.LocalAddress localAddress, Seasons.ModifierShop shop, Events.EventService events, SkillPoints.ExtraPoints extraPoints, SkillPoints.SkillCoins coins, SkillPoints.AllocatedPoints allocatedPoints)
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
                skillChanges.enable ? Changes.ServerBonuses.ForClient(multipliers.skillBuffMultipliers) : new(),
                skillChanges.enable && skillChanges.showEliteEffects,
                skillChanges.improvements with { enable = skillChanges.enable && skillChanges.improvements.enable },
                context.config.otherMods.skillsExtended,
                context.config.otherMods.classicMovement
            );

            return new ValueTask<string>(jsonUtil.Serialize(response));
        }

        public ValueTask<string> HandleSetAllocatedPoints(AllocatedPointsRequest request, MongoId session)
        {
            allocatedPoints.Set(session, request.points);
            return new ValueTask<string>("{}");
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

        public ValueTask<string> HandleGetModifiers(MongoId session)
        {
            return new ValueTask<string>(jsonUtil.Serialize(shop.Describe(session) with
            {
                extraPoints = extraPoints.Of(session),
                coins = SkillPoints.SkillCoins.IDS.ToDictionary(coin => coin.ToString(), coin => SkillPoints.SkillCoins.IsEnabled(context.config) ? coins.PointsOf(coin) : 0)
            }));
        }

        public async ValueTask<string> HandleBuyModifier(ModifierRequest request, MongoId session)
        {
            return (await shop.Buy(session, request.id, request.price, request.availablePoints)).ToJsonString();
        }

        public async ValueTask<string> HandleUndoModifier(ModifierRequest request, MongoId session)
        {
            return (await shop.Undo(session, request.id, request.availablePoints)).ToJsonString();
        }

        public ValueTask<string> HandleGetEvents(MongoId session) => new(jsonUtil.Serialize(events.Describe(session)));

        public ValueTask<string> HandlePickEvents(EventsRequest request, MongoId session)
        {
            events.PickForNewCharacter(session, request.events, request.season);
            return new ValueTask<string>("{}");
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

    public record ModifierRequest : IRequestData
    {
        public string? id { get; set; }
        public int price { get; set; }
        public int availablePoints { get; set; }
    }

    public record AllocatedPointsRequest : IRequestData
    {
        public Dictionary<string, int> points { get; set; } = [];
    }

    public record EventsRequest : IRequestData
    {
        public List<string> events { get; set; } = [];
        public string? season { get; set; }
    }

    //localPort is only reachable from the PC the server runs on
    public record SettingsPageResponse(string path, int localPort);

    public record MiscConfigResponse(bool disableScavRaids, RefDogtags refDogtags);

    public record RefDogtags(string traderId, double priceMultiplier, List<string> dogtags);

    public record SkillsConfigResponse(
        bool enable,
        double globalXPMultiplier,
        Dictionary<string, double> skillXPMultipliers,
        Dictionary<string, double> skillBuffMultipliers,
        bool showEliteEffects,
        GekoConfig.Improvements improvements,
        GekoConfig.OtherMods.SkillsExtended skillsExtended,
        GekoConfig.OtherMods.ClassicMovement classicMovement
    );
}
