using EFT;
using gekos_api.Game;
using gekos_api.Game.Modifiers;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json.Nodes;

namespace gekos_api.Features.Modifiers
{
    //The game's part of the Seasonal Character mod by homelessginger, which knows how to change the modifiers of a character while the game is running.
    //It's looked up by name, because this mod also has to work without it
    static class SeasonalCharacterClient
    {
        public const string GUID = "com.homelessginger.seasonalcharacter";
        private const BindingFlags MEMBERS = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        private static MethodInfo apply;
        private static MethodInfo edited;

        public static bool IsConnected => apply != null && edited != null;

        //Throws if something isn't there anymore
        public static void Connect()
        {
            Assembly assembly = Assembly()
                ?? throw new Exception("Seasonal Character isn't installed in BepInEx/plugins");

            MethodInfo applyReply = Find(assembly, "SeasonalCharacter.EditReply", "Apply", typeof(Profile), typeof(PerkManager), typeof(JsonObject));
            edited = Find(assembly, "SeasonalCharacter.Market", "Edited", typeof(Profile));
            apply = applyReply;
        }

        //Decides which version of a modifier counts if it's in several of the picked seasons, instead of letting the player choose
        public static void PickVersions(List<List<string>> order)
        {
            Type choice = Assembly()?.GetType("SeasonalCharacter.Choice") ?? throw new Exception("this version of Seasonal Character works differently than expected");
            SeasonVersionsHook.Creating = choice.GetField("Creating", MEMBERS) ?? throw new Exception("this version of Seasonal Character doesn't have Choice.Creating");
            SeasonVersionsHook.Has = Find(choice.Assembly, choice.FullName, "Has", typeof(string));
            SeasonVersionsHook.Pick = Find(choice.Assembly, choice.FullName, "Pick", typeof(string));
            SeasonVersionsHook.Options = Find(choice.Assembly, choice.FullName, "Options", typeof(string));
            foreach (List<string> versions in order)
            {
                foreach (string id in versions) SeasonVersionsHook.Order[id] = versions;
            }
            Hooks.Enable(new SeasonVersionsHook());

            //Only a text, so it doesn't matter much if it's not there
            Type tiles = choice.Assembly.GetType("SeasonalCharacter.SeasonTiles");
            SeasonPageTextHook.Refresh = tiles?.GetMethod("Refresh", MEMBERS, null, Type.EmptyTypes, null);
            SeasonPageTextHook.Text = tiles?.GetField("_status", MEMBERS);
            if (SeasonPageTextHook.Refresh != null && SeasonPageTextHook.Text != null) Hooks.Enable(new SeasonPageTextHook());
        }

        private static Assembly Assembly() => AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == "SeasonalCharacter");

        private static MethodInfo Find(Assembly assembly, string type, string method, params Type[] parameters)
        {
            return assembly.GetType(type)?.GetMethod(method, MEMBERS, null, parameters, null)
                ?? throw new Exception($"this version of Seasonal Character doesn't have {type}.{method}");
        }

        public static void Apply(Profile profile, JsonObject reply)
        {
            apply.Invoke(null, new object[] { profile, profile.Perks, reply });
            edited.Invoke(null, new object[] { profile });
        }
    }
}
