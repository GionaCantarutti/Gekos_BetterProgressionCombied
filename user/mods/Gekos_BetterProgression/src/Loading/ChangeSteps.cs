using GekosBetterProgression.Changes;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Models.Spt.Config;
using SPTarkov.Server.Core.Services.Ragfair;
using SPTarkov.Server.Core.Utils;

namespace GekosBetterProgression.Loading;

/// <summary>
/// Everything that changes the game's data, always in this order. The loadOrder options decide at which moment each group of them runs
/// </summary>
[Injectable(InjectionType.Singleton)]
public class ChangeSteps(
    Context context,
    SvmChanges svm,
    KnownMods mods,
    RagfairConfig ragfairConfig,
    RagfairPriceService ragfairPriceService,
    RandomUtil randomUtil
)
{
    private const LoadMoment ALWAYS = LoadMoment.normal;

    private LoadMoment now;

    public void Run(LoadMoment moment)
    {
        now = moment;
        svm.Protect(RunAll);
    }

    private void RunAll()
    {
        var cfg = context.config;
        var order = cfg.loadOrder;
        var traders = (LoadMoment)order.traders;
        var flea = (LoadMoment)order.fleaMarket;
        bool isBetterFlea = mods.HasBetterFlea;

        RunIf(cfg.algorithmicalRebalancing.enable, traders, () => AlgoRebalance.Core.AlgorithmicallyRebalance(context),
            "Running algorithmical rebalancing...",
            "Failed to run algorithmical rebalancing!");

        RunIf(cfg.secureContainerProgression.enable, ALWAYS, () => SecureContainerChanges.Apply(context),
            "Applying secure container changes...",
            "Failed to apply secure container changes!");

        RunIf(cfg.stashProgression.enable, ALWAYS, () => StashChanges.Apply(context),
            "Applying stash progression changes...",
            "Failed to apply stash progression changes!");

        RunIf(cfg.stashProgression.enable && cfg.stashProgression.removeStartingItems.Count > 0, ALWAYS, () => StartingItemChanges.Apply(context),
            "Removing starting items...",
            "Failed to remove starting items!");

        RunIf(!cfg.disableVibeCodedFeatures && cfg.fleaMarketChanges.changeUnlockLevel, flea, () => FleaLevelChanges.Apply(context),
            "Changing flea market unlock levels...",
            "Failed to change flea market unlock levels!");

        RunIf(cfg.fleaMarketChanges.barterOnly.enable, flea, () => BarterFlea.Apply(context, ragfairConfig, ragfairPriceService, randomUtil, isBetterFlea),
            "Making the flea market barter only...",
            "Failed to make the flea market barter only!");

        //Has to come before the flea market is disabled, for the same reason as the barter only one
        RunIf(cfg.seasonModifiers.enable && !cfg.fleaMarketChanges.barterOnly.enable, flea, () => { BarterFlea.Prepare(context, ragfairConfig, ragfairPriceService, randomUtil); return true; },
            null, "Failed to work out what barters can ask for!");

        RunIf(cfg.fleaMarketChanges.disableFleaMarket, flea, () => FleaChanges.Apply(context, ragfairConfig),
            "Disabling flea market...",
            "Failed to disable flea market!");

        RunIf(cfg.hideoutBuildsChanges.enable, order.hideout, () => BuildChanges.Apply(context),
            "Applying changes to hideout build costs...",
            "Failed to apply changes to hideout build costs!");

        RunIf(cfg.skillChanges.enable, order.skills, () => SkillChanges.Apply(context),
            "Applying changes to skills...",
            "Failed to apply changes to skills!");

        RunIf(AthleticsChanges.IsEnabled(cfg), ALWAYS, () => AthleticsChanges.Apply(context),
            "Splitting Athletics from Strength...",
            "Failed to split Athletics from Strength!");

        RunIf(SkillTexts.IsNeeded(cfg), ALWAYS, () => SkillTexts.Apply(context),
            "Changing the descriptions of skills...",
            "Failed to change the descriptions of skills!");

        RunIf(true, order.hideout, () => CraftingChanges.Apply(context),
            "Applying changes to craft times and output counts...",
            "Failed to apply changes to craft times and output counts!");

        RunIf(cfg.misc.arenaCrates.instantUnlock, order.hideout, () => ArenaCrateChanges.ApplyInstantUnlock(context),
            "Letting Arena crates be opened without unlocking them...",
            "Failed to let Arena crates be opened without unlocking them!");

        //The server remembers item prices from early on, so they can't be changed any later
        RunIf(true, ALWAYS, () => PriceChanges.Apply(context),
            "Applying changes to item prices...",
            "Failed to apply changes to item prices!");

        RunIf(cfg.misc.siccBuffs.enable, ALWAYS, () => SICCCaseChanges.Apply(context),
            "Applying changes to SICC container...",
            "Failed to apply changes to SICC container!");

        RunIf(true, order.quests, () => FirChanges.ApplyToQuests(context),
            "Changing FiR requirements of quests...",
            "Failed to change FiR requirements of quests!");

        RunIf(true, order.quests, () => FirChanges.ApplyToRepeatables(context),
            "Changing FiR requirements of repeatable quests...",
            "Failed to change FiR requirements of repeatable quests!");

        RunIf(true, order.quests, () => FirChanges.ApplyToHideout(context),
            "Changing FiR requirements of hideout builds...",
            "Failed to change FiR requirements of hideout builds!");

        RunIf(true, order.quests, () => FirChanges.ApplyToFlea(context),
            "Changing FiR requirements of flea market listings...",
            "Failed to change FiR requirements of flea market listings!");

        RunIf(cfg.misc.addCustomTrades, ALWAYS, () => AdditionalItemsChanges.Apply(context),
            "Adding custom items...",
            "Failed to add custom items!");

        RunIf(cfg.misc.addCustomTrades, traders, () => AdditionalTradesChanges.Apply(context),
            "Adding custom trades...",
            "Failed to add custom trades!");

        RunIf(cfg.bitcoinChanges.enable, ALWAYS, () => BitcoinChanges.ApplyValue(context),
            null, "Failed to change the value of bitcoins!");

        RunIf(cfg.bitcoinChanges.enable, order.hideout, () => BitcoinChanges.ApplyFarm(context),
            "Applying changes to bitcoin farming...",
            "Failed to apply changes to bitcoin farming!");

        RunIf(cfg.bitcoinChanges.enable, traders, () => BitcoinChanges.ApplyTrades(context),
            null, "Failed to stop traders from selling graphics cards!");

        RunIf(cfg.overrideInitialStanding.enable, traders, () => TraderStartRepChanges.Apply(context),
            "Setting initial trader standing...",
            "Failed to set initial trader standing!");

        RunIf(cfg.refChanges.enable, traders, () => RefChanges.Apply(context),
            "Applying changes to Ref item purchasing...",
            "Failed to apply changes to Ref item purchasing!");

        RunIf(cfg.misc.enableExtraQuestRewards, order.quests, () => AdditionalQuestRewardChanges.Apply(context),
            "Adding additional quest rewards...",
            "Failed to add additional quest rewards!");

        RunIf(cfg.misc.containerSizeChanges.enable, ALWAYS, () => ContainerChanges.Apply(context),
            "Applying changes to container sizes...",
            "Failed to change sizes of containers!");
    }

    /// <summary>Quests, hideout areas and crafts that weren't there yet at their usual moment. The steps skip everything they already changed</summary>
    public void CatchLateAdditions()
    {
        if (!context.config.loadOrder.catchLateAdditions) return;

        now = LoadMoment.afterOtherMods;
        svm.Protect(() =>
        {
            RunIf(context.config.hideoutBuildsChanges.enable, now, () => BuildChanges.Apply(context), null, "Failed to apply changes to hideout areas added by other mods!");
            RunIf(true, now, () => CraftingChanges.Apply(context), null, "Failed to apply changes to crafts added by other mods!");
            RunIf(true, now, () => FirChanges.ApplyToQuests(context), null, "Failed to change FiR requirements of quests added by other mods!");
            RunIf(true, now, () => FirChanges.ApplyToHideout(context), null, "Failed to change FiR requirements of hideout areas added by other mods!");
        });
    }

    private void RunIf(bool condition, LoadMoment when, Func<bool> action, string? progressMessage, string failMessage)
    {
        if (!condition || when != now) return;

        try
        {
            if (progressMessage is not null && !context.config.dev.muteProgressOnServerLoad) context.logger.Info(progressMessage);
            action();
        }
        catch (Exception ex)
        {
            context.logger.Error(failMessage);

            if (context.config.dev.showFullError)
            {
                context.logger.Error($"Error Details: {ex.Message}");
                context.logger.Error($"Stack Trace:\n{ex.StackTrace}");
            }
        }
    }
}

/// <summary>After nearly all other mods, right before the server copies what traders sell</summary>
[Injectable(TypePriority = OnLoadOrder.TraderCallbacks - 1000)]
public class BeforeTradersLoader(Context context, ChangeSteps steps) : IOnLoad
{
    public Task OnLoadAsync(CancellationToken cancellationToken)
    {
        if (context.IsInitialized) steps.Run(LoadMoment.beforeTradersOpen);
        return Task.CompletedTask;
    }
}

/// <summary>At the very end</summary>
[Injectable(TypePriority = OnLoadOrder.PostLoad + 1000)]
public class AfterOtherModsLoader(Context context, ChangeSteps steps) : IOnLoad
{
    public Task OnLoadAsync(CancellationToken cancellationToken)
    {
        if (!context.IsInitialized) return Task.CompletedTask;
        steps.Run(LoadMoment.afterOtherMods);
        steps.CatchLateAdditions();
        return Task.CompletedTask;
    }
}
