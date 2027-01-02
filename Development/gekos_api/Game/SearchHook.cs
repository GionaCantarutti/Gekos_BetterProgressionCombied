using Comfort.Common;
using EFT;
using EFT.InventoryLogic;
using EFT.InventoryLogic.Operations;
using HarmonyLib;
using SPTushonka.Reflection.Patching;
using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace gekos_api.Game
{
    //How fast a character searches. The game's own speeds are 2 seconds to open something and 1 or 2 for each item
    struct SearchPace
    {
        public float OpeningSpeed, ItemSpeed, InstantItemChance;
    }

    //Lets a feature decide how fast the player searches containers and bodies. The game waits in the middle of async methods, which can't be changed,
    //so this does the same steps in the same order with its own waits. Searches that are instant anyway are left to the game
    class SearchHook : ModulePatch
    {
        //Null leaves the search to the game
        public static Func<SkillManager, SearchPace?> Pace;

        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(ActiveSearchContentOperation), nameof(ActiveSearchContentOperation.ExecuteInternal));
        }

        [PatchPrefix]
        private static bool Prefix(ActiveSearchContentOperation __instance, Callback callback)
        {
            try
            {
                if (__instance.Instant || Pace?.Invoke(__instance._profile.Skills) is not SearchPace pace) return true;
                //The game also has to tell why it can't be searched
                if (ItemManipulator.CheckItemForLocked(__instance.Item).Failed) return true;

                Searches.Start(__instance, callback, pace);
                return false;
            }
            catch (Exception e)
            {
                Hooks.Failed("start a search", e);
                return true;
            }
        }
    }

    public class Searches : MonoBehaviour
    {
        private const float OPENING_SECONDS = 2f;

        private class Search
        {
            public ActiveSearchContentOperation Operation;
            public Callback Callback;
            public SearchPace Pace;
            public bool Opening;
            public float Wait;
        }

        //The elite level of Search allows two at once
        private static readonly List<Search> running = new List<Search>();

        public Searches(IntPtr pointer) : base(pointer) { }

        internal static void Start(ActiveSearchContentOperation operation, Callback callback, SearchPace pace)
        {
            var search = new Search { Operation = operation, Callback = callback, Pace = pace, Opening = operation._firstSearch };
            search.Wait = search.Opening ? OPENING_SECONDS / pace.OpeningSpeed : NextItem(pace);
            running.Add(search);
        }

        private static float NextItem(SearchPace pace)
        {
            return UnityEngine.Random.value < pace.InstantItemChance ? 0f : UnityEngine.Random.Range(1, 3) / pace.ItemSpeed;
        }

        private void Update()
        {
            //Finishing one can start another
            for (int i = running.Count - 1; i >= 0; i--)
            {
                Search search = running[i];
                bool done;
                try
                {
                    search.Wait -= Time.unscaledDeltaTime;
                    done = Continue(search);
                }
                catch (Exception e)
                {
                    Hooks.Failed("search a container", e);
                    done = true;
                }
                if (!done) continue;

                running.RemoveAt(i);
                try
                {
                    search.Callback.Succeed();
                }
                catch (Exception e)
                {
                    Hooks.Failed("finish a search", e);
                }
            }
        }

        //Returns true once there's nothing left to do
        private static bool Continue(Search search)
        {
            ActiveSearchContentOperation operation = search.Operation;
            while (!operation.Terminated)
            {
                if (search.Wait > 0f) return false;

                if (search.Opening)
                {
                    search.Opening = false;
                    operation.SearchItem();
                }
                else if (operation.TryFindUnknownItem(out Item found))
                {
                    operation.DiscoverItem(found);
                }

                if (!operation.TryFindUnknownItem(out _))
                {
                    operation._searchController.OnItemFullySearched();
                    return true;
                }
                search.Wait = NextItem(search.Pace);
            }
            return true;
        }
    }
}
