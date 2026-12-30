using SPTushonka.Reflection.Patching;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using TMPro;

namespace gekos_api.Game.Modifiers
{
    //The page with the seasons says that you choose between versions, which isn't the case then
    class SeasonPageTextHook : ModulePatch
    {
        private const string YOU_CHOOSE = "you choose which one you want";

        public static MethodInfo Refresh;
        public static FieldInfo Text;

        protected override MethodBase GetTargetMethod() => Refresh;

        [PatchPostfix]
        private static void Postfix()
        {
            try
            {
                if (Text.GetValue(null) is TextMeshProUGUI text && text != null) text.text = text.text.Replace(YOU_CHOOSE, "one of them is picked for you");
            }
            catch (Exception e)
            {
                Hooks.Failed("change the text about seasons", e);
            }
        }
    }

    //Seasonal Character is about to list the versions of a modifier to choose from, one for each season that has it.
    //With only one left it doesn't show the buttons for them
    class SeasonVersionsHook : ModulePatch
    {
        public static MethodInfo Options;
        public static MethodInfo Has;
        public static MethodInfo Pick;
        public static FieldInfo Creating;

        //By each version's ID all of them, starting with the one that counts
        public static readonly Dictionary<string, List<string>> Order = new Dictionary<string, List<string>>();

        protected override MethodBase GetTargetMethod() => Options;

        [PatchPrefix]
        private static void Prefix(object __instance, string id, out string __state)
        {
            __state = null;
            try
            {
                //Characters that already exist keep what they have
                if (!(bool)Creating.GetValue(null) || !Order.TryGetValue(id, out List<string> versions)) return;
                __state = versions.FirstOrDefault(version => (bool)Has.Invoke(__instance, new object[] { version }));
                if (__state != null) Pick.Invoke(__instance, new object[] { __state });
            }
            catch (Exception e)
            {
                Hooks.Failed("pick the version of a modifier", e);
            }
        }

        [PatchPostfix]
        private static void Postfix(string __state, List<(string Id, string Tag)> __result)
        {
            if (__state != null && __result.Any(option => option.Id == __state)) __result.RemoveAll(option => option.Id != __state);
        }
    }
}
