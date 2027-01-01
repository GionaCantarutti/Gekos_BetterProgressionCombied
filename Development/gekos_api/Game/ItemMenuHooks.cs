using EFT.InventoryLogic;
using EFT.UI;
using HarmonyLib;
using Il2CppSystem.Threading.Tasks;
using SPTushonka.Reflection.Patching;
using System;
using System.Reflection;
using UnityEngine;

namespace gekos_api.Game
{
    //Which options an item has in its menu. The game only lets crates be unpacked, but everything after this works with any item
    class ItemOptionsHook : ModulePatch
    {
        public static event Func<Item, bool> CanUnpack;

        protected override MethodBase GetTargetMethod() => AccessTools.PropertyGetter(typeof(Item), nameof(Item.ItemInteractionButtons));

        [PatchPostfix]
        private static void Postfix(Item __instance, ref Il2CppSystem.Collections.Generic.IEnumerable<EItemInfoButton> __result)
        {
            try
            {
                if (CanUnpack?.Invoke(__instance) != true) return;
                var options = new Il2CppSystem.Collections.Generic.List<EItemInfoButton>(__result);
                options.Add(EItemInfoButton.Unpack);
                __result = options.Cast<Il2CppSystem.Collections.Generic.IEnumerable<EItemInfoButton>>();
            }
            catch (Exception e)
            {
                Hooks.Failed("add an option to an item", e);
            }
        }
    }

    //The menu from right clicking an item is about to open
    class ItemMenuHook : ModulePatch
    {
        public static Item Current { get; private set; }

        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(ItemUiContext), nameof(ItemUiContext.ShowContextMenu), new[] { typeof(ItemContext), typeof(Vector2) });
        }

        [PatchPrefix]
        private static void Prefix(ItemContext itemContext)
        {
            try
            {
                Current = itemContext?.Item;
            }
            catch (Exception e)
            {
                Hooks.Failed("open the menu of an item", e);
            }
        }
    }

    //The option to unpack an item has been added to its menu
    class UnpackOptionHook : ModulePatch
    {
        public static event Action<Item, ContextMenuButton> Added;

        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(InteractionButtonsContainer), nameof(InteractionButtonsContainer.CreateContextButton), new[]
            {
                typeof(string), typeof(string), typeof(SimpleContextMenuButton), typeof(RectTransform), typeof(Sprite),
                typeof(Il2CppSystem.Action), typeof(Il2CppSystem.Action), typeof(bool), typeof(bool)
            });
        }

        [PatchPostfix]
        private static void Postfix(string key, SimpleContextMenuButton __result)
        {
            try
            {
                if (!string.Equals(key, nameof(EItemInfoButton.Unpack), StringComparison.OrdinalIgnoreCase) || ItemMenuHook.Current == null) return;
                ContextMenuButton button = __result?.TryCast<ContextMenuButton>();
                if (button != null) Added?.Invoke(ItemMenuHook.Current, button);
            }
            catch (Exception e)
            {
                Hooks.Failed("change the menu of an item", e);
            }
        }
    }

    //An item is being unpacked. The task is done once the server has answered
    class UnpackHook : ModulePatch
    {
        public static event Action<Item, Task> Started;

        protected override MethodBase GetTargetMethod() => AccessTools.Method(typeof(ItemUiContext), nameof(ItemUiContext.UnpackItem));

        [PatchPostfix]
        private static void Postfix(Item targetItem, Task<Comfort.Common.IResult> __result)
        {
            try
            {
                if (targetItem != null && __result != null) Started?.Invoke(targetItem, __result);
            }
            catch (Exception e)
            {
                Hooks.Failed("unpack an item", e);
            }
        }
    }
}
