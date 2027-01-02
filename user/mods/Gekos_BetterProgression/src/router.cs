using GekosBetterProgression.Changes;
using GekosBetterProgression.Seasons;
using GekosBetterProgression.SkillPoints;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Utils;
using SPTarkov.Server.Core.Utils;

namespace GekosBetterProgression;

/// <summary>What the client asks for</summary>
[Injectable]
public class Router(JsonUtil jsonUtil, Callbacks callbacks, ModifierShop shop, Events.EventService events, AllocatedPoints allocatedPoints) : StaticRouter(jsonUtil, [
    Answer("/server-config-router/skillpoints", jsonUtil, _ => callbacks.SkillPoints()),
    Answer("/server-config-router/skillsconfig", jsonUtil, _ => callbacks.Skills()),
    Answer("/server-config-router/athletics", jsonUtil, _ => callbacks.Athletics()),
    Answer("/server-config-router/misc", jsonUtil, _ => callbacks.Misc()),
    Answer("/server-config-router/settingspage", jsonUtil, _ => callbacks.SettingsPage()),
    Answer("/gekos-better-progression/modifiers", jsonUtil, callbacks.Modifiers),
    Answer("/gekos-better-progression/events", jsonUtil, events.Describe),

    new RouteAction<AllocatedPointsRequest>("/gekos-better-progression/skillpoints/allocated", (_, request, session, _, _) =>
    {
        allocatedPoints.Set(session, request.points);
        return new ValueTask<string>("{}");
    }),
    new RouteAction<EventsRequest>("/gekos-better-progression/events/new-character", (_, request, session, _, _) =>
    {
        events.PickForNewCharacter(session, request.events, request.season);
        return new ValueTask<string>("{}");
    }),
    new RouteAction<ModifierRequest>("/gekos-better-progression/modifiers/buy", async (_, request, session, _, _) =>
        (await shop.Buy(session, request.id, request.price, request.availablePoints)).ToJsonString()),
    new RouteAction<ModifierRequest>("/gekos-better-progression/modifiers/undo", async (_, request, session, _, _) =>
        (await shop.Undo(session, request.id, request.availablePoints)).ToJsonString())
])
{
    private static RouteAction<EmptyRequestData> Answer(string url, JsonUtil json, Func<MongoId, object> answer)
    {
        return new(url, (_, _, session, _, _) => new ValueTask<string>(json.Serialize(answer(session))!));
    }
}

[Injectable]
public class Callbacks(Context context, Web.LocalAddress localAddress, ModifierShop shop, ExtraPoints extraPoints, SkillCoins coins)
{
    public object SkillPoints() => context.config.skillChanges.skillPointsSystem with { enable = AllocatedPoints.IsEnabled(context.config) };

    public object Athletics() => context.config.skillChanges.athletics with { enable = AthleticsChanges.IsEnabled(context.config) };

    public object SettingsPage() => new SettingsPageResponse(Web.SettingsUi.PAGE, localAddress.Port);

    //When the whole module is off the client gets values that change nothing
    public object Skills()
    {
        var skillChanges = context.config.skillChanges;
        var multipliers = skillChanges.customMultipliers;

        return new SkillsConfigResponse(
            skillChanges.enable,
            skillChanges.enable ? multipliers.globalXPMultiplier : 1,
            skillChanges.enable ? multipliers.skillXPMultipliers : new(),
            skillChanges.enable ? ServerBonuses.ForClient(multipliers.skillBuffMultipliers) : new(),
            skillChanges.enable && skillChanges.showEliteEffects,
            skillChanges.improvements with { enable = SkillTexts.IsNeeded(context.config) },
            context.config.otherMods.skillsExtended,
            context.config.otherMods.classicMovement
        );
    }

    public object Modifiers(MongoId session) => shop.Describe(session) with
    {
        extraPoints = extraPoints.Of(session),
        coins = SkillCoins.IDS.ToDictionary(coin => coin.ToString(), coin => SkillCoins.IsEnabled(context.config) ? coins.PointsOf(coin) : 0)
    };

    public object Misc()
    {
        var refChanges = context.config.refChanges;

        return new MiscConfigResponse(
            context.config.misc.disableScavRaids,
            new RefDogtags(
                RefChanges.REF_TRADER_ID,
                refChanges.enable ? refChanges.dogtagPriceMultiplier : 1,
                Utils.GetDogtagsList(context).Select(id => id.ToString()).ToList()
            )
        );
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
