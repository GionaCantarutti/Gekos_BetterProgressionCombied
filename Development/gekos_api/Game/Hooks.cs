using SPTushonka.Reflection.Patching;
using System;
using System.Collections.Generic;

namespace gekos_api.Game
{
    //Everything in this folder depends on how the game works internally, and it's the only code that does.
    //See "Updating to a new version of the game" in BUILD.md
    static class Hooks
    {
        private static readonly HashSet<Type> active = new HashSet<Type>();

        //Hooks that only make sense together. If the game changed and one of them can't be applied then none are,
        //because half a feature can do damage (skill XP counted with the wrong level, for example).
        //More than one feature can need the same hook, it's only applied once
        public static void Enable(params ModulePatch[] hooks)
        {
            var enabled = new List<ModulePatch>();
            try
            {
                foreach (ModulePatch hook in hooks)
                {
                    if (active.Contains(hook.GetType())) continue;
                    hook.Enable();
                    enabled.Add(hook);
                    active.Add(hook.GetType());
                }
            }
            catch
            {
                enabled.Reverse();
                foreach (ModulePatch hook in enabled) Undo(hook);
                throw;
            }
        }

        private static void Undo(ModulePatch hook)
        {
            active.Remove(hook.GetType());
            Try($"undo {hook.GetType().Name}", () => hook.Disable());
        }

        //An exception must never get back into the game's own code, it would interrupt whatever the game was doing
        public static void Failed(string what, Exception e)
        {
            Plugin.LogSource.LogError($"Failed to {what}: {e}");
        }

        //For what happens all the time, it's only worth reporting once. The caller sets it back to false when it works again
        public static void Failed(string what, Exception e, ref bool reported)
        {
            if (!reported) Failed(what, e);
            reported = true;
        }

        public static void Try(string what, Action action)
        {
            try
            {
                action();
            }
            catch (Exception e)
            {
                Failed(what, e);
            }
        }

        //Tells the features that listen to a hook. Without creating anything, some of these happen very often
        public static void Raise<T>(string what, Action<T> listeners, T value)
        {
            try
            {
                listeners?.Invoke(value);
            }
            catch (Exception e)
            {
                Failed(what, e);
            }
        }
    }
}
