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
        private static float longestTap;
        private static float pressedFor;
        private static bool waiting;

        public Throwables(IntPtr pointer) : base(pointer) { }

        public static void Enable(ThrowablesConfig config)
        {
            if (config.throwSpeedPerLevel > 0)
            {
                GrenadeSpeedHook.Speed = player => 1f + player.Skills.ThrowingSpeedBuff.Value;
                Hooks.Enable(new GrenadeSpeedHook());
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
            GrenadeKeyHook.Pressed = KeyPressed;
            Hooks.Enable(new GrenadeKeyHook(), new QuickThrowHook());
            Plugin.Instance.AddComponent<Throwables>();
            SkillImprovements.Add(skills => skills.Throwing, EBuffId.ThrowingStrengthBuff, SkillImprovements.QUICK_THROW, _ => AddedSkills.NewEliteBonus(SkillImprovements.QUICK_THROW));
        }

        private static bool KeyPressed(Player player)
        {
            if (!player.IsYourPlayer || !player.Skills.Throwing.HasEliteBonus(SkillImprovements.QUICK_THROW)) return false;
            waiting = true;
            pressedFor = 0f;
            return true;
        }

        private void Update()
        {
            if (!waiting) return;
            try
            {
                pressedFor += Time.unscaledDeltaTime;
                bool held = GrenadeKeyHook.IsHeld();
                if (held && pressedFor < longestTap) return;

                waiting = false;
                GrenadeKeyHook.Continue(throwRightAway: !held);
            }
            catch (Exception e)
            {
                waiting = false;
                Hooks.Failed("take out a grenade", e);
            }
        }
    }
}
