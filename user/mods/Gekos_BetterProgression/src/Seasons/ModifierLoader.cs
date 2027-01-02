using System.Reflection;
using System.Text.Json;
using SPTarkov.DI.Annotations;
using SPTarkov.Reflection.Patching;
using SPTarkov.Server.Core.Callbacks;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Helpers;
using SPTarkov.Server.Core.Helpers.Server;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Eft.Profile;
using SPTarkov.Server.Core.Models.Eft.Seasons;
using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.Server.Core.Routers;
using SPTarkov.Server.Core.Services.Profile;
using SPTarkov.Server.Core.Utils;

namespace GekosBetterProgression.Seasons;

/// <summary>
/// Adds the modifiers of this mod to the ones of Seasonal Character. Has to run right after it, that's when its season files have been read
/// </summary>
[Injectable(TypePriority = OnLoadOrder.PostLoad + 2)]
public class ModifierLoader(
    Context context,
    SeasonalCharacterMod mod,
    ModifierShop shop,
    CharacterTrades trades,
    SeasonTable seasons,
    LocaleTable locales,
    ImageRouter images,
    ModHelper modHelper,
    HttpResponseUtil http
) : IOnLoad
{
    public Task OnLoadAsync(CancellationToken cancellationToken)
    {
        if (!context.IsInitialized || !context.config.seasonModifiers.enable || !mod.IsInstalled) return Task.CompletedTask;

        try
        {
            //The modifiers come last. If one of the patches can't be applied then none of them get added, instead of having some without an effect
            mod.Connect();
            ModifierListPatch.Shop = shop;
            ModifierListPatch.Http = http;
            ModifierListPatch.Seasons = seasons;
            new ModifierListPatch().Enable();
            PickedModifiersPatch.Shop = shop;
            PickedModifiersPatch.Logger = context.logger;
            new PickedModifiersPatch().Enable();
            trades.Enable();
            AddModifiers();
            if (context.config.seasonModifiers.freePoints > 0) AllowFreePoints();
        }
        catch (Exception e)
        {
            mod.Disconnect();
            context.logger.Error($"Season modifiers are turned off, because this version of Seasonal Character or SPT works differently than expected: {e.Message}. Everything else works as usual");
        }
        return Task.CompletedTask;
    }

    private void AllowFreePoints()
    {
        try
        {
            FreePointsPatch.Shop = shop;
            FreePointsPatch.Check = mod.PointsCheck();
            new FreePointsPatch().Enable();
            shop.HasFreePoints = true;
            if (mod.IsGuess) context.logger.Warning($"This version of Seasonal Character checks modifier points somewhere new ({FreePointsPatch.Check.Name}). Free modifier points should still work, but if they don't then set freePoints to 0");
        }
        catch (Exception e)
        {
            context.logger.Error($"Characters start without free modifier points, because this version of Seasonal Character works differently than expected: {e.Message}");
        }
    }

    //All of them are added no matter the settings, because characters that already have one keep it. The settings decide what's offered
    private void AddModifiers()
    {
        var own = context.config.seasonModifiers.ownModifiers;
        string pictures = System.IO.Path.Combine(modHelper.GetAbsolutePathToModFolder(Assembly.GetExecutingAssembly()), "images");
        var noFlea = seasons.Perks.Personal.Where(modifier => ModifierRules.BlocksFlea(modifier, mod)).ToList();

        foreach (var modifier in OwnModifiers.All)
        {
            var excludes = OwnModifiers.Paces.Contains(modifier) ? OwnModifiers.Paces.Where(other => other != modifier).Select(other => other.Id).ToList() : [];
            if (modifier == OwnModifiers.CashIsTrash)
            {
                excludes.AddRange(noFlea.Select(other => other.Id));
                foreach (var other in noFlea) other.MutuallyExclusiveSeasonalPerkIds = [.. other.MutuallyExclusiveSeasonalPerkIds ?? [], modifier.Id];
            }

            string id = modifier.Id.ToString();
            seasons.Perks.Personal.Add(new SeasonalPerk
            {
                Id = modifier.Id,
                Type = "personal",
                ImageUrl = modifier.Picture + ".png",
                Points = modifier.Settings(own).modifierPoints,
                Effects = [new SeasonalPerkEffect { EffectId = "stub" }],
                MutuallyExclusiveSeasonalPerkIds = excludes
            });
            mod.Names[id] = modifier.Name;
            images.AddRoute(modifier.Picture, System.IO.Path.Combine(pictures, modifier.Key + ".png"));
        }
        mod.AddOns.Add(("Geko's Better Progression", OwnModifiers.All.Count(modifier => modifier.Settings(own).enable)));

        foreach (var language in locales.Global.Values)
        {
            language.AddTransformer(texts =>
            {
                if (texts is null) return texts;
                foreach (var modifier in OwnModifiers.All)
                {
                    texts[$"{modifier.Id} name"] = modifier.Name;
                    texts[$"{modifier.Id} description"] = "• " + modifier.Describe(own);
                }
                return texts;
            });
        }
    }
}

//The list of modifiers that the game gets
public class ModifierListPatch : AbstractPatch
{
    public static ModifierShop Shop = null!;
    public static HttpResponseUtil Http = null!;
    public static SeasonTable Seasons = null!;

    protected override MethodBase GetTargetMethod() => typeof(GameCallbacks).GetMethod(nameof(GameCallbacks.GetSeasonalPerks))!;

    [PatchPrefix]
    static bool Prefix(MongoId sessionID, ref ValueTask<string> __result)
    {
        __result = new ValueTask<string>(Http.GetBody(Shop.ListFor(sessionID, Seasons.Perks)));
        return false;
    }
}

//Seasonal Character doesn't allow spending more points than the picked drawbacks give
public class FreePointsPatch : AbstractPatch
{
    public static ModifierShop Shop = null!;
    public static MethodBase Check = null!;

    protected override MethodBase GetTargetMethod() => Check;

    //As if there was one more drawback. It's a new list, so that the character doesn't end up having it
    [PatchPrefix]
    static void Prefix(ref List<SeasonalPerk> __0) => __0 = [.. __0, new SeasonalPerk { Id = new MongoId(), Type = "personal", ImageUrl = "", Points = Shop.FreePoints, Effects = [], MutuallyExclusiveSeasonalPerkIds = [] }];
}

//Modifiers that aren't offered are already hidden from the page. This is for a game that was started before the settings changed
public class PickedModifiersPatch : AbstractPatch
{
    private const string PICKED = "seasonalPerkIds";

    public static ModifierShop Shop = null!;
    public static ILoggerWrapper Logger = null!;

    protected override MethodBase GetTargetMethod() => typeof(CreateProfileService).GetMethod(nameof(CreateProfileService.CreateProfile))!;

    [PatchPrefix]
    static void Prefix(ProfileCreateRequestData request)
    {
        try
        {
            if (request.ExtensionData?.TryGetValue(PICKED, out var raw) != true || raw is null) return;

            var picked = JsonSerializer.Deserialize<List<string>>(raw is JsonElement json ? json.GetRawText() : JsonSerializer.Serialize(raw)) ?? [];
            var allowed = picked.Where(id => !Shop.IsForbiddenAtCreation(id)).ToList();
            if (allowed.Count == picked.Count) return;

            request.ExtensionData[PICKED] = JsonSerializer.SerializeToElement(allowed);
            Logger.Warning($"{picked.Count - allowed.Count} of the picked modifiers can't be picked with the current settings and were left out");
        }
        catch (Exception e)
        {
            Logger.Error($"Couldn't check the picked modifiers: {e.Message}");
        }
    }
}
