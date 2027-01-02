using EFT;
using gekos_api.Game;
using gekos_api.Game.Skills;
using gekos_api.Helpers;
using System;
using UnityEngine;

namespace gekos_api.Features.Improvements
{
    //Tapping the grenade key at elite level throws one right away, which needs to wait and see if the key is let go
    public class Throwables : MonoBehaviour
    {
        //How long ago the key can have been let go when the game reacts to it
        private const float RELEASED_JUST_NOW = 0.25f;

        private static float longestTap;
        private static float pressedAt, lastHeldAt = float.NegativeInfinity;
        private static bool wasHeld;
        private static bool waiting;
        private static bool reportedFailure;

        public Throwables(IntPtr pointer) : base(pointer) { }

        public static void Enable(ThrowablesConfig config)
        {
            if (config.throwSpeedPerLevel > 0)
            {
                GrenadeSpeed.Multiplier = player => 1f + player.Skills.ThrowingSpeedBuff.Value;
                Hooks.Enable(new GrenadeSpeedHook(), new GrenadeThrowSpeedHook(), new QuickThrowSpeedHook());
                SkillImprovements.Add(skills => skills.Throwing, EBuffId.ThrowingStrengthBuff, SkillImprovements.THROW_SPEED,
                    skills => skills.ThrowingSpeedBuff.PerLevel(SkillImprovements.Percent(config.throwSpeedPerLevel)));
            }

            if (config.throwStrengthWorks)
            {
                GrenadeStrengthHook.Bonus = player => player.Skills.ThrowingStrengthBuff.Value;
                Hooks.Enable(new GrenadeStrengthHook());
            }

            if (!config.quickThrow) return;
            longestTap = config.quickThrowMaxSeconds;
            GrenadeKeyHook.Used = KeyUsed;
            Hooks.Enable(new GrenadeKeyHook(), new QuickThrowHook());
            Plugin.Instance.AddComponent<Throwables>();
            SkillImprovements.Add(skills => skills.Throwing, EBuffId.ThrowingStrengthBuff, SkillImprovements.QUICK_THROW, _ => AddedSkills.NewEliteBonus(SkillImprovements.QUICK_THROW));
        }

        private static float PressedFor => lastHeldAt - pressedAt;

        private static GrenadeKeyReaction KeyUsed(Player player)
        {
            if (!player.IsYourPlayer || !player.Skills.Throwing.HasEliteBonus(SkillImprovements.QUICK_THROW)) return GrenadeKeyReaction.TakeOut;
            if (UpdateKey())
            {
                waiting = true;
                return GrenadeKeyReaction.Wait;
            }
            bool tapped = Time.unscaledTime - lastHeldAt < RELEASED_JUST_NOW && PressedFor < longestTap;
            return tapped ? GrenadeKeyReaction.ThrowRightAway : GrenadeKeyReaction.TakeOut;
        }

        //Returns true while the key is held
        private static bool UpdateKey()
        {
            bool held = GrenadeKeyHook.IsHeld();
            if (held)
            {
                if (!wasHeld) pressedAt = Time.unscaledTime;
                lastHeldAt = Time.unscaledTime;
            }
            wasHeld = held;
            return held;
        }

        private void Update()
        {
            if (!Characters.InRaid) return;
            try
            {
                bool held = UpdateKey();
                if (!waiting || (held && PressedFor < longestTap)) return;

                waiting = false;
                GrenadeKeyHook.Continue(throwRightAway: !held);
            }
            catch (Exception e)
            {
                waiting = false;
                if (!reportedFailure) Hooks.Failed("take out a grenade", e);
                reportedFailure = true;
            }
        }
    }
}
