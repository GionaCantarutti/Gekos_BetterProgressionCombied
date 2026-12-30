using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using SPTarkov.DI.Annotations;
using SPTarkov.Reflection.Patching;
using SPTarkov.Server.Core.Controllers;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Eft.Hideout;
using SPTarkov.Server.Core.Models.Eft.Inventory;
using SPTarkov.Server.Core.Models.Eft.ItemEvent;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Servers;

namespace GekosBetterProgression.Changes;

/// <summary>
/// Locked crates from Arena. In the base game they have to be unlocked at the workbench first, and some of them have no recipe at all
/// </summary>
public static class ArenaCrateChanges
{
    //Every locked crate and what unlocking it gives
    public static readonly Dictionary<MongoId, MongoId> UNLOCKED = new()
    {
        [ItemTpl.BARTER_LOCKED_EQUIPMENT_CRATE_COMMON] = ItemTpl.ARENACONTAINER_ARENA_GEARCRATE_GREEN_OPEN,
        [ItemTpl.BARTER_LOCKED_EQUIPMENT_CRATE_RARE] = ItemTpl.ARENACONTAINER_ARENA_GEARCRATE_BLUE_OPEN,
        [ItemTpl.BARTER_LOCKED_EQUIPMENT_CRATE_EPIC] = ItemTpl.ARENACONTAINER_ARENA_GEARCRATE_VIOLET_OPEN,
        [ItemTpl.BARTER_LOCKED_EQUIPMENT_CRATE_BATTLEPASS_0] = ItemTpl.ARENACONTAINER_ARENA_GEARCRATE_BP_SEASON0_OPEN,
        [ItemTpl.BARTER_LOCKED_SUPPLY_CRATE_COMMON] = ItemTpl.ARENACONTAINER_ARENA_JUNKCRATE_GREEN_OPEN,
        [ItemTpl.BARTER_LOCKED_SUPPLY_CRATE_RARE] = ItemTpl.ARENACONTAINER_ARENA_JUNKCRATE_BLUE_OPEN,
        [ItemTpl.BARTER_LOCKED_SUPPLY_CRATE_EPIC] = ItemTpl.ARENACONTAINER_ARENA_JUNKCRATE_VIOLET_OPEN,
        [ItemTpl.BARTER_LOCKED_VALUABLES_CRATE_COMMON] = ItemTpl.ARENACONTAINER_ARENA_JEWELRYCRATE_GREEN_OPEN,
        [ItemTpl.BARTER_LOCKED_VALUABLES_CRATE_RARE] = ItemTpl.ARENACONTAINER_ARENA_JEWELRYCRATE_BLUE_OPEN,
        [ItemTpl.BARTER_LOCKED_VALUABLES_CRATE_EPIC] = ItemTpl.ARENACONTAINER_ARENA_JEWELRYCRATE_VIOLET_OPEN,
        [ItemTpl.BARTER_LOCKED_WEAPON_CRATE_COMMON] = ItemTpl.ARENACONTAINER_ARENA_WEAPONCRATE_GREEN_OPEN,
        [ItemTpl.BARTER_LOCKED_WEAPON_CRATE_RARE] = ItemTpl.ARENACONTAINER_ARENA_WEAPONCRATE_BLUE_OPEN,
        [ItemTpl.BARTER_LOCKED_WEAPON_CRATE_EPIC] = ItemTpl.ARENACONTAINER_ARENA_WEAPONCRATE_VIOLET_OPEN
    };

    /// <summary>
    /// The game decides what can be done with an item by what kind of item it is. Making locked crates the same kind as unlocked ones
    /// gives them the action that opens them, and the server then treats them as if they had been unlocked
    /// </summary>
    public static bool ApplyInstantUnlock(Context context)
    {
        var items = context.tables.Templates.Items;

        foreach (var (lockedId, unlockedId) in UNLOCKED)
        {
            if (!items.TryGetValue(lockedId, out var locked) || !items.TryGetValue(unlockedId, out var unlocked)
                || locked.Properties is not { } properties || unlocked.Properties is not { } source)
            {
                context.logger.Warning($"Skipping Arena crate {lockedId}: it doesn't exist");
                continue;
            }

            locked.Parent = unlocked.Parent;

            //What this kind of item has and other ones don't
            properties.Grids = (source.Grids ?? []).Select((grid, index) => grid with { Id = GridId(lockedId, index), Parent = lockedId.ToString() }).ToList();
            properties.Slots = source.Slots;
            properties.SearchSound = source.SearchSound;
            properties.BlocksArmorVest = source.BlocksArmorVest;
            properties.CanPutIntoDuringTheRaid = source.CanPutIntoDuringTheRaid;
            properties.CantRemoveFromSlotsDuringRaid = source.CantRemoveFromSlotsDuringRaid;
            properties.ForbidMissingVitalParts = source.ForbidMissingVitalParts;
            properties.ForbidNonEmptyContainers = source.ForbidNonEmptyContainers;
        }

        new OpenLockedCratePatch().Enable();
        return true;
    }

    //Unique for every grid and identical between server restarts
    private static string GridId(MongoId crate, int index)
    {
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes($"geko-crate:{crate}:{index}"));
        return Convert.ToHexString(hash, 0, 12).ToLowerInvariant();
    }

    /// <summary>Crafts that are still running need their recipe to finish, so those stay until the next time the server starts</summary>
    public static void BanRecipes(List<HideoutProduction> recipes, IEnumerable<MongoId> running)
    {
        var keep = running.ToHashSet();
        recipes.RemoveAll(recipe => UNLOCKED.ContainsValue(recipe.EndProduct) && !keep.Contains(recipe.Id));
    }
}

/// <summary>
/// The loot of a crate is set for its unlocked version, so that's what a locked one has to be by the time the server opens it
/// </summary>
public class OpenLockedCratePatch : AbstractPatch
{
    protected override MethodBase GetTargetMethod()
    {
        return typeof(InventoryController).GetMethod(nameof(InventoryController.OpenRandomLootContainer))!;
    }

    [PatchPrefix]
    static void Prefix(PmcData pmcData, OpenRandomLootContainerRequestData request, out (Item crate, MongoId locked)? __state)
    {
        __state = null;
        var crate = pmcData.Inventory?.Items?.FirstOrDefault(item => item.Id == request.Item);
        if (crate is null || !ArenaCrateChanges.UNLOCKED.TryGetValue(crate.Template, out var unlocked)) return;

        __state = (crate, crate.Template);
        crate.Template = unlocked;
    }

    //If it couldn't be opened, for example because the stash is full, the player still has the locked crate.
    //If it was opened the crate is gone and this changes nothing
    [PatchPostfix]
    static void Postfix((Item crate, MongoId locked)? __state)
    {
        if (__state is { } state) state.crate.Template = state.locked;
    }
}

//Has to run after the profiles are loaded, to know which crafts are still running
[Injectable(TypePriority = OnLoadOrder.SaveCallbacks + 1)]
public class ArenaCrateRecipeBan(Context context, SaveServer saveServer) : IOnLoad
{
    public Task OnLoadAsync(CancellationToken cancellationToken)
    {
        if (!context.IsInitialized || !context.config.misc.arenaCrates.banUnlockRecipes) return Task.CompletedTask;

        var running = saveServer.GetProfiles().Values
            .SelectMany(profile => profile.CharacterData?.PmcData?.Hideout?.Production?.Keys.ToList() ?? []);
        if (context.tables.Hideout.Production.Recipes is { } recipes) ArenaCrateChanges.BanRecipes(recipes, running);

        return Task.CompletedTask;
    }
}
