using System.Reflection;
using SPTarkov.Reflection.Patching;
using SPTarkov.Server.Core.Controllers;
using SPTarkov.Server.Core.Extensions;
using SPTarkov.Server.Core.Generators.Loot;
using SPTarkov.Server.Core.Generators.RepeatableQuests;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Eft.Inventory;
using SPTarkov.Server.Core.Models.Eft.ItemEvent;
using SPTarkov.Server.Core.Models.Spt.Bots;
using SPTarkov.Server.Core.Models.Spt.Config;
using SPTarkov.Server.Core.Services.InRaid;

namespace GekosBetterProgression.SkillPoints;

public static class CoinPatches
{
    public static SkillCoins Coins = null!;
    public static Context Context = null!;

    //A mistake with a coin must never stop a raid from loading
    public static void Try(Action action)
    {
        try
        {
            action();
        }
        catch (Exception e)
        {
            Context.logger.Error($"Failed to add a skill coin: {e}");
        }
    }
}

/// <summary>The client uses a coin with the same request that unpacks a crate</summary>
public class UseCoinPatch : AbstractPatch
{
    protected override MethodBase GetTargetMethod() => typeof(InventoryController).GetMethod(nameof(InventoryController.OpenRandomLootContainer))!;

    [PatchPrefix]
    static bool Prefix(PmcData pmcData, OpenRandomLootContainerRequestData request, MongoId sessionId, ItemEventRouterResponse output)
    {
        var coin = pmcData.Inventory?.Items?.FirstOrDefault(item => item.Id == request.Item);
        if (coin is null || !SkillCoins.IDS.Contains(coin.Template)) return true;

        CoinPatches.Coins.Use(coin, pmcData, sessionId, output);
        return false;
    }
}

public class TaskRewardPatch : AbstractPatch
{
    protected override MethodBase GetTargetMethod() => typeof(RepeatableQuestRewardGenerator).GetMethod(nameof(RepeatableQuestRewardGenerator.GenerateReward))!;

    [PatchPostfix]
    static void Postfix(RepeatableQuestConfig repeatableConfig, Dictionary<string, List<Reward>>? __result)
    {
        if (__result?.GetValueOrDefault("Success") is { } rewards) CoinPatches.Try(() => CoinPatches.Coins.AddToTask(repeatableConfig.Name, rewards));
    }
}

/// <summary>Comes before the rest of the loot, while there's still space</summary>
public class BossLootPatch : AbstractPatch
{
    protected override MethodBase GetTargetMethod() => typeof(BotLootGenerator).GetMethod(nameof(BotLootGenerator.GenerateLoot))!;

    [PatchPrefix]
    static void Prefix(MongoId botId, BotGenerationDetails botGenerationDetails, BotBaseInventory botInventory)
    {
        CoinPatches.Try(() => CoinPatches.Coins.AddToBoss(botId, botGenerationDetails.Role, botInventory));
    }
}

/// <summary>Each container has one chance no matter how much is in it. The coin takes the place of something else</summary>
public class ContainerLootPatch : AbstractPatch
{
    protected override MethodBase GetTargetMethod() => typeof(LocationLootGenerator).GetMethod("AddLootToContainer", BindingFlags.Instance | BindingFlags.NonPublic)!;

    [PatchPostfix]
    static void Postfix(StaticContainerData __result, IEnumerable<StaticForced>? staticForced)
    {
        if (CoinPatches.Coins.RollContainer() is { } coin) CoinPatches.Try(() => Add(coin, __result.Template!, staticForced ?? []));
    }

    public static void Add(MongoId coin, SpawnpointTemplate container, IEnumerable<StaticForced> forced)
    {
        var items = container.Items.ToList();
        string root = items[0].Id;
        //What always has to be there, such as items for quests
        var needed = forced.Where(item => item.ContainerId == container.Id).Select(item => item.ItemTpl).ToHashSet();
        var replaceable = items.Where(item => item.ParentId == root && !needed.Contains(item.Template)).ToList();
        if (replaceable.Count == 0 && items.Count > 1) return;

        var replaced = replaceable.Count > 0 ? replaceable[Random.Shared.Next(replaceable.Count)] : null;
        if (replaced is not null)
        {
            var gone = items.Cast<Item>().ToList().GetItemWithChildren(replaced.Id).Select(item => item.Id).ToHashSet();
            items.RemoveAll(item => gone.Contains(item.Id));
        }

        items.Add(new Item
        {
            Id = new MongoId(),
            Template = coin,
            ParentId = root,
            SlotId = "main",
            Location = replaced?.Location ?? new ItemLocationOrIndex(new ItemLocation { X = 0, Y = 0, R = ItemRotation.Horizontal }),
            Upd = new Upd { StackObjectsCount = 1 }
        }.ToLootItem());
        container.Items = items;
    }
}

/// <summary>Loose loot is a lot quicker to check than containers, so it has a chance of its own</summary>
public class LooseLootPatch : AbstractPatch
{
    protected override MethodBase GetTargetMethod() => typeof(LocationLootGenerator).GetMethod(nameof(LocationLootGenerator.GenerateDynamicLoot))!;

    [PatchPostfix]
    static void Postfix(LooseLoot dynamicLootDist, List<SpawnpointTemplate> __result)
    {
        CoinPatches.Try(() =>
        {
            var needed = (dynamicLootDist.SpawnpointsForced ?? []).Select(spot => spot.Template?.Id).ToHashSet();
            foreach (var spot in __result)
            {
                if (spot.IsAlwaysSpawn || needed.Contains(spot.Id) || CoinPatches.Coins.RollLooseLoot() is not { } coin) continue;

                var item = new Item { Id = new MongoId(), Template = coin, Upd = new Upd { StackObjectsCount = 1 } };
                spot.Items = [item.ToLootItem()];
                spot.Root = item.Id;
            }
        });
    }
}

/// <summary>Goes in before everything else, the crate could be full otherwise</summary>
public class AirdropLootPatch : AbstractPatch
{
    protected override MethodBase GetTargetMethod() => typeof(AirdropService).GetMethods(BindingFlags.Instance | BindingFlags.NonPublic)
        .Single(method => method.Name == "GetLootThatFitsContainer" && method.GetParameters().Length == 3);

    [PatchPrefix]
    static void Prefix(ref IEnumerable<List<Item>> crateLootPool)
    {
        if (CoinPatches.Coins.RollAirdrop() is not { } coin) return;
        crateLootPool = crateLootPool.Prepend([new Item { Id = new MongoId(), Template = coin, Upd = new Upd { StackObjectsCount = 1 } }]);
    }
}
