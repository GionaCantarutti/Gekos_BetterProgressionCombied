using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Helpers.Bot;
using SPTarkov.Server.Core.Helpers.Profile;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Eft.ItemEvent;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Models.Spt.Config;
using SPTarkov.Server.Core.Services.Items;
using SPTarkov.Server.Core.Utils;
using GekosBetterProgression.Changes;

namespace GekosBetterProgression.SkillPoints;

/// <summary>
/// Coins that give skill points when used. This adds them to the game and to every place that gives them
/// </summary>
[Injectable(InjectionType.Singleton)]
public class SkillCoins(
    Context context,
    ItemConfig itemConfig,
    ItemFilterService itemFilter,
    InventoryHelper inventoryHelper,
    BotConfig botConfig,
    BotGeneratorHelper botGeneratorHelper,
    RandomUtil random)
{
    public static readonly MongoId NORMAL = "6a9a3c1062467538d70a5c93";
    public static readonly MongoId GOLDEN = "6a9a3c101ca0f5c510bc3fc8";
    public static readonly MongoId[] IDS = [NORMAL, GOLDEN];
    private static readonly MongoId OFFER = "6a9a3c1017fb3efe0959d976";
    private static readonly MongoId GOLDEN_OFFER = "6a9a3c10b27d40c85e61fa93";

    //What the coins get everything from that isn't set here. To the game they're just another valuable, the client adds the option to use them
    private static readonly MongoId BASE_ITEM = ItemTpl.BARTER_PHYSICAL_BITCOIN;

    private GekoConfig.SkillChanges.SkillPointSources Sources => context.config.skillChanges.skillPointSources;

    public static bool IsEnabled(GekoConfig config) => config.skillChanges.enable && config.skillChanges.skillPointsSystem.enable && config.skillChanges.skillPointSources.enable;

    public int PointsOf(MongoId item) => item == NORMAL ? Sources.pointsPerCoin : item == GOLDEN ? Sources.pointsPerGoldenCoin : 0;

    /// <summary>The coins always exist, otherwise turning them off would break the profiles that have some</summary>
    public void AddItems()
    {
        AddItem(NORMAL, "skillcoin_silver", "Skill coin", $"A skill point coin from Norvinsk. Use it outside of a raid to gain {Points(NORMAL)}.");
        AddItem(GOLDEN, "skillcoin_gold", "Golden skill coin", $"A rare skill point coin from Norvinsk. Use it outside of a raid to gain {Points(GOLDEN)}.");
    }

    private string Points(MongoId coin) => PointsOf(coin) == 1 ? "1 skill point" : $"{PointsOf(coin)} skill points";

    private void AddItem(MongoId id, string model, string name, string description)
    {
        var templates = context.tables.Templates;
        var source = templates.Items[BASE_ITEM];
        int points = PointsOf(id);

        templates.Items[id] = source with
        {
            Id = id,
            Name = model,
            Properties = source.Properties! with
            {
                Name = model,
                ShortName = model,
                Description = model,
                Prefab = new Prefab { Path = $"gekos-progression/{model}.bundle", Rcid = "" },
                BackgroundColor = "red",
                Width = 1,
                Height = 1,
                Weight = 0.03,
                StackMaxSize = 1,
                DiscardLimit = -1,
                IsUnsaleable = true,
                CanSellOnRagfair = false,
                CanRequireOnRagfair = false
            }
        };
        templates.Handbook.Items.Add(new HandbookItem { Id = id, ParentId = templates.Handbook.Items.First(item => item.Id == BASE_ITEM).ParentId, Price = 1 });
        Utils.AddToLocale(context, id, name, points == 1 ? "SKILL" : $"SKILL {points}", description);
        foreach (var trader in context.tables.Traders.Values) trader.Base.ItemsBuyProhibited?.IdList?.Add(id);

        //Keeps them off the flea market and out of everything that picks random items, such as the rewards of tasks and the loot of PMCs
        itemConfig.Blacklist.Add(id);
        itemFilter.AddItemToBlacklistCache([id]);
    }

    public void KeepOutOfSecureContainers()
    {
        var containers = context.tables.Templates.Items.Values.Where(item => item.Parent == BaseClasses.MOB_CONTAINER);
        var filters = containers.SelectMany(item => item.Properties?.Grids ?? []).SelectMany(grid => grid.Properties?.Filters ?? []);
        foreach (var filter in filters) (filter.ExcludedFilter ??= []).UnionWith(IDS);
    }

    public bool AddSources()
    {
        new UseCoinPatch().Enable();

        foreach (var quests in new[] { Sources.bossQuests, Sources.storyChapters }.Where(quests => quests.enable))
        {
            AddToQuests(NORMAL, quests.coins);
            AddToQuests(GOLDEN, quests.goldenCoins);
        }
        if (Sources.refOffer.enable)
        {
            AddToRef(OFFER, NORMAL, Sources.refOffer.price, Sources.refOffer.perRestock, Sources.refOffer.loyaltyLevel);
            AddToRef(GOLDEN_OFFER, GOLDEN, Sources.refOffer.goldenPrice, Sources.refOffer.goldenPerRestock, Sources.refOffer.goldenLoyaltyLevel);
        }
        if (Sources.weeklyTasks.enable || Sources.dailyTasks.enable) new TaskRewardPatch().Enable();
        if (Sources.bosses.enable) new BossLootPatch().Enable();
        if (Sources.loot.enable)
        {
            new ContainerLootPatch().Enable();
            new LooseLootPatch().Enable();
            new AirdropLootPatch().Enable();
        }
        return true;
    }

    public void Use(Item coin, PmcData pmc, MongoId session, ItemEventRouterResponse output)
    {
        //Other mods can make items stackable, and the whole stack is used at once
        int points = PointsOf(coin.Template) * (int)(coin.Upd?.StackObjectsCount ?? 1);
        inventoryHelper.RemoveItem(pmc, coin.Id, session, output);
        ExtraPoints.AddFromCoin(context.profileHelper.GetFullProfile(session), points);
    }

    private void AddToQuests(MongoId coin, Dictionary<string, int> quests)
    {
        foreach (var (id, count) in quests)
        {
            if (count <= 0) continue;
            if (!context.tables.Templates.Quests.TryGetValue(id, out var quest) || quest.Rewards?.GetValueOrDefault("Success") is not { } rewards)
            {
                context.logger.Warning($"Quest {id} doesn't exist, so it can't give any skill coins");
                continue;
            }
            rewards.Add(Reward(coin, count, rewards));
        }
    }

    private void AddToRef(MongoId offer, MongoId coin, int price, int perRestock, int loyaltyLevel)
    {
        if (perRestock <= 0) return;

        var assort = context.tables.Traders[RefChanges.REF_TRADER_ID].Assort;
        assort.Items.Add(new Item
        {
            Id = offer,
            Template = coin,
            ParentId = "hideout",
            SlotId = "hideout",
            Upd = new Upd { StackObjectsCount = perRestock, UnlimitedCount = false, BuyRestrictionMax = perRestock, BuyRestrictionCurrent = 0 }
        });
        assort.BarterScheme[offer] = [[new BarterScheme { Template = Money.GP, Count = price }]];
        assort.LoyalLevelItems[offer] = loyaltyLevel;
    }

    /// <param name="others">The other rewards of the same task, it goes after them</param>
    private static Reward Reward(MongoId coin, int count, List<Reward> others)
    {
        var items = Enumerable.Range(0, count).Select(_ => new Item { Id = new MongoId(), Template = coin, Upd = new Upd { StackObjectsCount = 1 } }).ToList();
        return new Reward
        {
            Id = new MongoId(),
            Type = RewardType.Item,
            Index = others.Count,
            Target = items[0].Id,
            Value = count,
            Items = items,
            FindInRaid = true,
            IsEncoded = false,
            Unknown = false,
            GameMode = ["regular", "pve", "pvp-season"],
            AvailableInGameEditions = []
        };
    }

    public void AddToTask(string name, List<Reward> rewards)
    {
        var task = name.StartsWith("Weekly", StringComparison.OrdinalIgnoreCase) ? Sources.weeklyTasks : Sources.dailyTasks;
        if (!task.enable) return;

        AddToTask(NORMAL, task.chance, task.coins, rewards);
        AddToTask(GOLDEN, task.goldenChance, task.goldenCoins, rewards);
    }

    private void AddToTask(MongoId coin, double chance, int[] amount, List<Reward> rewards)
    {
        if (!random.GetChance100(chance)) return;

        int count = random.GetInt(amount[0], amount[1]);
        if (count > 0) rewards.Add(Reward(coin, count, rewards));
    }

    public void AddToBoss(MongoId bot, string role, BotBaseInventory inventory)
    {
        bool isBoss = botConfig.Bosses.Contains(role, StringComparer.OrdinalIgnoreCase) && !Sources.bosses.exceptions.Contains(role, StringComparer.OrdinalIgnoreCase);
        if (!isBoss || Roll(Sources.bosses.chance) is not { } coin) return;

        var item = new Item { Id = new MongoId(), Template = coin, Upd = new Upd { StackObjectsCount = 1 } };
        botGeneratorHelper.AddItemWithChildrenToEquipmentSlot(bot, [EquipmentSlots.Pockets, EquipmentSlots.TacticalVest, EquipmentSlots.Backpack], item.Id, coin, [item], inventory);
    }

    public MongoId? RollContainer() => Roll(Sources.loot.containerChance);
    public MongoId? RollLooseLoot() => Roll(Sources.loot.looseLootChance);
    public MongoId? RollAirdrop() => Roll(Sources.loot.airdropChance);

    //The chances can be far below 1%, GetChance100 would round them
    private MongoId? Roll(double percent)
    {
        if (Random.Shared.NextDouble() * 100 >= percent) return null;
        return Random.Shared.NextDouble() * 100 < Sources.goldenCoinChance ? GOLDEN : NORMAL;
    }
}

//After everything else has changed the traders and the items, none of that should affect the coins
[Injectable(TypePriority = OnLoadOrder.TraderRegistration + 101)]
public class SkillCoinLoader(Context context, SkillCoins coins) : IOnLoad
{
    public Task OnLoadAsync(CancellationToken cancellationToken)
    {
        if (!context.IsInitialized) return Task.CompletedTask;

        CoinPatches.Coins = coins;
        CoinPatches.Context = context;
        try
        {
            coins.AddItems();
            if (!context.config.skillChanges.skillPointSources.allowInSecureContainers) coins.KeepOutOfSecureContainers();
            if (SkillCoins.IsEnabled(context.config)) coins.AddSources();
        }
        catch (Exception e)
        {
            context.logger.Error($"Failed to add skill coins: {(context.config.dev.showFullError ? e : e.Message)}");
        }
        return Task.CompletedTask;
    }
}
