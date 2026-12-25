using EFT;
using System;
using System.Collections.Generic;

namespace gekos_api.Game.Skills
{
    //What features need to know about skills, without them having to know how the game stores it
    static class SkillExtensions
    {
        //The level that was earned with XP, without anything that features add to it
        public static int NativeLevel(this BaseSkill skill)
        {
            bool previous = LevelMode.Switch(true);
            try
            {
                return skill.GetLevelForValue(skill.ClampCurrent(skill.Current));
            }
            finally
            {
                LevelMode.Native = previous;
            }
        }

        //False for the ones that only exist to be shown on screen
        public static bool IsReal(this Skill skill) => skill != null && !(skill is FakeSkill);

        //Tells apart the skills of different characters. Game objects are wrapped on demand, so two references to
        //the same one can only be compared by their pointer
        public static IntPtr OwnerPointer(this Skill skill) => skill.SkillManager?.Pointer ?? IntPtr.Zero;

        //Multiplies the bonuses that have a multiplier. Only correct right after the game calculated them
        public static void MultiplyBonuses(this Skill skill, Dictionary<EBuffId, float> multipliers)
        {
            if (skill.Buffs == null) return;

            bool elite = skill.SummaryLevel > 50;

            foreach (SkillManager.Buff buff in skill.Buffs)
            {
                if (buff == null || !multipliers.TryGetValue(buff.Id, out float multiplier)) continue;
                if (!(buff is SkillManager.FloatBuff floatBuff)) continue;

                //Buffs that weren't just recalculated still have the multiplier applied from before
                bool recalculated = floatBuff.BaseRuleFunc != null || (elite && floatBuff.EliteRuleFunc != null);
                if (recalculated) floatBuff.Value *= multiplier;
            }
        }

        public static void RecalculateBonuses(this SkillManager manager)
        {
            if (manager?.Skills == null) return;

            foreach (Skill skill in manager.Skills)
            {
                try
                {
                    skill.UpdateRules();
                }
                catch (Exception e)
                {
                    Hooks.Failed($"update the bonuses of {skill.Id}", e);
                }
            }
        }
    }
}
