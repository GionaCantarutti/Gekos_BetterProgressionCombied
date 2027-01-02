using System.Collections;
using GekosBetterProgression.Events;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Models.Spt.Config;
using SPTarkov.Server.Core.Models.Spt.Tables;

namespace GekosBetterProgression.Loading;

/// <summary>
/// Finds out what SVM (Server Value Modifier) changes by comparing the data from before and after it, and puts those values back if this mod changes them too.
/// Lists keep what both mods do to them
/// </summary>
[Injectable(InjectionType.Singleton)]
public class SvmChanges(
    Context context,
    KnownMods mods,
    TemplateTable templates,
    TradersTable traders,
    HideoutTable hideout,
    GlobalTable globals,
    RagfairConfig ragfairConfig,
    QuestConfig questConfig
)
{
    private DataSnapshot? before;
    private List<DataSnapshot.Change> changes = [];
    private List<(IDictionary Dictionary, object Key)> entries = [];
    private HashSet<object> changed = new(ReferenceEqualityComparer.Instance);

    /// <summary>The level at which the flea market unlocks without SVM</summary>
    public int? FleaLevelBefore { get; private set; }

    private bool IsNeeded => mods.HasSvm && context.IsInitialized;
    private bool Wins => context.config.otherMods.svm.whoWins == SvmRule.svm;

    public void Before()
    {
        if (!IsNeeded) return;
        FleaLevelBefore = (int)globals.Configuration.RagFair.MinUserLevel;
        if (Wins) before = Read();
    }

    public void After()
    {
        if (before is null) return;
        var after = Read();
        changes = before.ChangesUntil(after);
        entries = before.EntriesChangedUntil(after);
        changed = changes.Select(change => change.Owner).ToHashSet(ReferenceEqualityComparer.Instance);
        before = null;
        if (changes.Count > 0) context.logger.Info("SVM is installed, so its values win wherever both mods change the same thing. That can be changed in the settings for other mods");
    }

    private DataSnapshot Read() => new([templates, traders, hideout, globals, ragfairConfig, questConfig]);

    /// <summary>True if this should be left alone, because SVM has already changed it</summary>
    public bool Owns(object? data) => data is not null && changed.Contains(data);

    public void Protect(Action action)
    {
        if (changes.Count == 0)
        {
            action();
            return;
        }

        var values = changes.Select(change => DataSnapshot.Read(change.Owner)).ToList();
        var entryValues = entries.Select(entry => entry.Dictionary[entry.Key]).ToList();
        action();
        for (int i = 0; i < changes.Count; i++) changes[i].KeepValues(values[i]);
        for (int i = 0; i < entries.Count; i++)
        {
            if (entries[i].Dictionary.Contains(entries[i].Key)) entries[i].Dictionary[entries[i].Key] = entryValues[i];
        }
    }
}

[Injectable(TypePriority = OnLoadOrder.Preload + 9)]
public class BeforeSvmLoader(SvmChanges svm) : IOnLoad
{
    public Task OnLoadAsync(CancellationToken cancellationToken)
    {
        svm.Before();
        return Task.CompletedTask;
    }
}

[Injectable(TypePriority = OnLoadOrder.Preload + 1001)]
public class AfterSvmLoader(SvmChanges svm) : IOnLoad
{
    public Task OnLoadAsync(CancellationToken cancellationToken)
    {
        svm.After();
        return Task.CompletedTask;
    }
}
