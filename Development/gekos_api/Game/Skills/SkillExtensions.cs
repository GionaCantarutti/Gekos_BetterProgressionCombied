using EFT;
using System;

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

        //Lets a feature change the bonuses. Only correct right after the game calculated them
        public static void ChangeBonuses(this Skill skill, Func<Skill, EBuffId, float, float> change)
        {
            if (skill.Buffs == null) return;

            bool elite = skill.SummaryLevel > 50;

            foreach (SkillManager.Buff buff in skill.Buffs)
            {
                if (!(buff is SkillManager.FloatBuff floatBuff)) continue;

                //Buffs that weren't just recalculated still have the change applied from before
                bool recalculated = floatBuff.BaseRuleFunc != null || (elite && floatBuff.EliteRuleFunc != null);
                if (recalculated) floatBuff.Value = change(skill, buff.Id, floatBuff.Value);
            }
        }

        //What the trader takes off the price of healing at the highest loyalty level, on top of the bonus of Charisma
        public static float LoyaltyHealingDiscount(this Skill charisma)
        {
            return Math.Min(charisma.SummaryLevel, 50) * charisma.SkillManager.Settings.Charisma.BonusSettings.LevelBonusSettings.HealthRestoreTraderDiscount;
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
