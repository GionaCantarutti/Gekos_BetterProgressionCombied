using Comfort.Common;
using EFT;
using EFT.InventoryLogic;
using gekos_api.Logic;
using HarmonyLib;
using SPTushonka.Reflection.Patching;
using System;
using System.Reflection;
using UnityEngine;

namespace gekos_api.Game
{
    //The game takes the walking and sprinting speed straight from the level of Strength, not from one of its bonuses.
    //While this is on, that level is being read to calculate a speed and for nothing else
    static class SpeedCalculation
    {
        [ThreadStatic]
        private static bool running;

        public static bool Running
        {
            get => running;
            set => running = value;
        }

        public static bool Start()
        {
            bool previous = running;
            running = true;
            return previous;
        }

        //They are separate classes so that the build can check each one of them against the game
        public static ModulePatch[] Hooks() => new ModulePatch[] { new MaxSpeedHook(), new SpeedLimitHook(), new VaultingSpeedLimitHook() };
    }

    class MaxSpeedHook : ModulePatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.Method(typeof(MovementContext), nameof(MovementContext.UpdateStrengthCurveCache));
        [PatchPrefix] private static void Prefix(out bool __state) => __state = SpeedCalculation.Start();
        [PatchFinalizer] private static void Finalizer(bool __state) => SpeedCalculation.Running = __state;
    }

    class SpeedLimitHook : ModulePatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.Method(typeof(MovementContext), nameof(MovementContext.UpdateCharacterControllerSpeedLimit));
        [PatchPrefix] private static void Prefix(out bool __state) => __state = SpeedCalculation.Start();
        [PatchFinalizer] private static void Finalizer(bool __state) => SpeedCalculation.Running = __state;
    }

    class VaultingSpeedLimitHook : ModulePatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.Method(typeof(MovementContext), nameof(MovementContext.UpdateVaultingSpeedLimit));
        [PatchPrefix] private static void Prefix(out bool __state) => __state = SpeedCalculation.Start();
        [PatchFinalizer] private static void Finalizer(bool __state) => SpeedCalculation.Running = __state;
    }

    //Remembers the speed that the game gives to a character, before other mods change it
    class GameSpeedHook : ModulePatch
    {
        public static float Walk, Sprint;

        protected override MethodBase GetTargetMethod() => AccessTools.Method(typeof(MovementContext), nameof(MovementContext.UpdateStrengthCurveCache));

        [PatchPostfix]
        [HarmonyPriority(Priority.First)]
        private static void Postfix(MovementContext __instance)
        {
            Walk = __instance.MaxSpeed;
            Sprint = __instance.SprintingSpeed;
        }
    }

    //Lets a feature change how much speed a character gains from its level. The game keeps the result until the level changes
    class SpeedGainHook : ModulePatch
    {
        //Gets the skills of the character
        public static Func<SkillManager, float> Multiplier;

        //If true it starts from the speed of the game instead of the one that other mods have set
        public static bool IgnoreOtherMods;

        //The game's walking speeds go from 0 to 1
        private const float MAX_WALK = 1f;

        protected override MethodBase GetTargetMethod() => AccessTools.Method(typeof(MovementContext), nameof(MovementContext.UpdateStrengthCurveCache));

        [PatchPostfix]
        [HarmonyPriority(Priority.Last)]
        private static void Postfix(MovementContext __instance)
        {
            if (Multiplier == null) return;
            try
            {
                if (IgnoreOtherMods)
                {
                    __instance.MaxSpeed = GameSpeedHook.Walk;
                    __instance.SprintingSpeed = GameSpeedHook.Sprint;
                }

                Player player = __instance._player;
                float multiplier = Multiplier(player.Skills);
                if (multiplier == 1f)
                {
                    if (player.IsYourPlayer) SpeedLimiterHook.Headroom = 1f;
                    return;
                }

                //X is the speed at level 0
                GlobalConfiguration config = Singleton<GlobalConfiguration>.Instance;
                float walk = __instance.MaxSpeed, sprint = __instance.SprintingSpeed;
                __instance.MaxSpeed = Math.Min(MAX_WALK, SkillMath.MultiplyGain(config.WalkSpeed.x, walk, multiplier));
                __instance.SprintingSpeed = SkillMath.MultiplyGain(config.SprintSpeed.x, sprint, multiplier);

                //The game adds 1 to the sprinting speed when it uses it
                SpeedLimiterHook.Headroom = Math.Max(1f, Math.Max(__instance.MaxSpeed / walk, (__instance.SprintingSpeed + 1f) / (sprint + 1f)));
            }
            catch (Exception e)
            {
                Hooks.Failed("change the speed of a character", e);
            }
        }
    }

    //In raids the game doesn't let the player move faster than what it expects from their level. It works out that limit on its own,
    //so it has to go up together with the speed. Only the character being played has a limiter
    class SpeedLimiterHook : ModulePatch
    {
        public static float Headroom = 1f;

        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(SpeedLimiter), nameof(SpeedLimiter.Update), new[] { typeof(EPlayerState), typeof(int), typeof(float) });
        }

        [PatchPostfix]
        private static void Postfix(SpeedLimiter __instance)
        {
            if (Headroom > 1f) __instance.Speed *= Headroom;
        }
    }

    //Gets the inertia, from 0 to 1, that the game would give to a character, how much it carries and between which weights it's overweight
    delegate float InertiaRule(SkillManager skills, float inertia, float weight, Vector2 overweightLimits);

    //Lets a feature change the inertia of a character and nothing else. The same method also works out stamina drain, speed limits,
    //noise and fall damage from the weight, so the weight has to stay the same. The limits it uses for inertia are only used for that,
    //so they are swapped while the method runs for ones that result in the wanted inertia
    class InertiaHook : ModulePatch
    {
        public static InertiaRule Rule;

        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(Physical), nameof(Physical.OnWeightUpdated));
        }

        [PatchPrefix]
        private static void Prefix(Physical __instance, out Vector3? __state)
        {
            __state = null;
            if (Rule == null) return;
            try
            {
                Player player = __instance._player;
                SkillManager skills = player?.Skills;
                if (skills == null) return;

                Inventory inventory = player.Inventory;
                float weight = skills.StrengthBuffElite.Value ? inventory.TotalWeightEliteSkill : inventory.TotalWeight;
                if (weight <= 0f) return;

                Vector3 limits = __instance.BaseInertiaLimits;
                float inertia = __instance.CalculateValue(limits, weight);
                float wanted = Rule(skills, inertia, weight, __instance.BaseOverweightLimits);
                if (wanted == inertia) return;

                __instance.BaseInertiaLimits = new Vector3(0f, InertiaMath.LimitFor(weight, wanted), 1f);
                __state = limits;
            }
            catch (Exception e)
            {
                Hooks.Failed("change the inertia of a character", e);
            }
        }

        [PatchFinalizer]
        private static void Finalizer(Physical __instance, Vector3? __state)
        {
            if (__state.HasValue) __instance.BaseInertiaLimits = __state.Value;
        }
    }

    //A character starts vaulting over something or climbing on it
    class VaultHook : ModulePatch
    {
        public static event Action<Player> Vaulted;

        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(VaultingMovementState), nameof(VaultingMovementState.Enter));
        }

        [PatchPostfix]
        private static void Postfix(VaultingMovementState __instance)
        {
            try
            {
                Vaulted?.Invoke(__instance.MovementContext._player);
            }
            catch (Exception e)
            {
                Hooks.Failed("react to a vault", e);
            }
        }
    }

    static class Movement
    {
        //The game only does this when something it knows about changes
        public static void Recalculate(Player player)
        {
            player.MovementContext.OnStrengthSkillLevelChanged();
            player.Physical.OnWeightUpdated();
        }

        public static bool InVehicle(this Player player) => player.BtrState != EPlayerBtrState.Outside && player.BtrState != EPlayerBtrState.Approach;
    }
}
