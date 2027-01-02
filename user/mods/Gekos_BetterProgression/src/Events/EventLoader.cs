using System.Reflection;
using SPTarkov.DI.Annotations;
using SPTarkov.Reflection.Patching;
using SPTarkov.Server.Core.Callbacks;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Services.Profile;
using SPTarkov.Server.Core.Services.Server;

namespace GekosBetterProgression.Events;

//Late, so that the events of other mods are already there
[Injectable(TypePriority = OnLoadOrder.PostLoad + 100)]
public class EventLoader(Context context, EventService events) : IOnLoad
{
    public Task OnLoadAsync(CancellationToken cancellationToken)
    {
        if (!events.IsOn) return Task.CompletedTask;
        try
        {
            events.FindSeasons();
            events.FindEvents();
            EventPatches.Logger = context.logger;
            new GameStartPatch().Enable();
            new CharacterCreatedPatch().Enable();
        }
        catch (Exception e)
        {
            context.logger.Error($"Seasonal events can't be picked for characters: {e.Message}. Everything else works as usual");
            if (context.config.dev.showFullError) context.logger.Error(e.ToString());
        }
        return Task.CompletedTask;
    }
}

public static class EventPatches
{
    public static EventService Events = null!;
    public static ILoggerWrapper Logger = null!;

    //A mistake with an event must never stop the game from starting
    public static async Task Try(Func<Task> action, string failMessage)
    {
        try
        {
            await action();
        }
        catch (Exception e)
        {
            Logger.Error($"{failMessage}: {e}");
        }
    }

    public static void Try(Action action, string failMessage) => _ = Try(() => { action(); return Task.CompletedTask; }, failMessage);
}

//The server looks at the date in here
public class CalendarPatch : AbstractPatch
{
    protected override MethodBase GetTargetMethod() => typeof(PostDbLoadService).GetMethod(nameof(PostDbLoadService.PerformPostDbLoadActions))!;

    [PatchPrefix]
    static void Prefix() => EventPatches.Events.StopCalendar();
}

//The first thing that the game asks for after picking a profile. What events change is only sent after this
public class GameStartPatch : AbstractPatch
{
    protected override MethodBase GetTargetMethod() => typeof(GameCallbacks).GetMethod(nameof(GameCallbacks.GameStart))!;

    [PatchPrefix]
    static void Prefix(MongoId sessionID) => EventPatches.Try(() => EventPatches.Events.SwitchTo(sessionID), "Couldn't switch the seasonal events");
}

public class CharacterCreatedPatch : AbstractPatch
{
    protected override MethodBase GetTargetMethod() => typeof(CreateProfileService).GetMethod(nameof(CreateProfileService.CreateProfile))!;

    [PatchPrefix]
    static void Prefix(MongoId sessionId) => EventPatches.Try(() => EventPatches.Events.KeepAfterPrestige(sessionId), "Couldn't keep the seasonal events after a prestige");

    [PatchPostfix]
    static void Postfix(MongoId sessionId, ref ValueTask<string> __result) => __result = Finish(sessionId, __result);

    private static async ValueTask<string> Finish(MongoId sessionId, ValueTask<string> creating)
    {
        string result = await creating;
        await EventPatches.Try(() => EventPatches.Events.FinishNewCharacter(sessionId), "Couldn't save the seasonal events of the new character");
        return result;
    }
}
