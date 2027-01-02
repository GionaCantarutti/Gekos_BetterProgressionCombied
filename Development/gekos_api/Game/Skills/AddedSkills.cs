using EFT;
using EFT.UI;
using HarmonyLib;
using SPTushonka.Reflection.Patching;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace gekos_api.Game.Skills
{
    //A set of skills was built and doesn't have any progress yet. The right moment to add new ones.
    //Every character has its own set, bots included, and the game builds more of them for its own use
    class SkillsCreatedHook : ModulePatch
    {
        public static event Action<SkillManager> Created;

        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Constructor(typeof(SkillManager), Type.EmptyTypes);
        }

        [PatchPostfix]
        private static void Postfix(SkillManager __instance)
        {
            try
            {
                Created?.Invoke(__instance);
            }
            catch (Exception e)
            {
                Hooks.Failed("add a new skill", e);
            }
        }
    }

    //A skill went up or down a level thanks to XP
    class LevelChangedHook : ModulePatch
    {
        public static event Action<Skill> Changed;

        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(Skill), nameof(Skill.LevelChanged));
        }

        [PatchPostfix]
        private static void Postfix(Skill __instance)
        {
            try
            {
                Changed?.Invoke(__instance);
            }
            catch (Exception e)
            {
                Hooks.Failed("react to a skill changing level", e);
            }
        }
    }

    //The game has no way of adding skills or bonuses, their IDs are fixed. New ones have to take over IDs that it has but doesn't use
    static class AddedSkills
    {
        //Null if the character doesn't have it
        public static Skill Find(this SkillManager manager, ESkillId id)
        {
            return manager?.Skills != null && manager.TryGetSkill(id, out Skill skill) ? skill : null;
        }

        public static SkillManager.Buff Bonus(this Skill skill, EBuffId id)
        {
            foreach (SkillManager.Buff buff in skill.Buffs)
            {
                if (buff != null && buff.Id == id) return buff;
            }
            return null;
        }

        public static float BonusValue(this Skill skill, EBuffId id) => skill.Bonus(id) is SkillManager.FloatBuff buff ? buff.Value : 0f;
        public static bool HasEliteBonus(this Skill skill, EBuffId id) => skill.Bonus(id) is SkillManager.BooleanBuff buff && buff.Value;

        public static SkillManager.Buff NewBonus(EBuffId id, float perLevel) => new SkillManager.FloatBuff { Id = id }.PerLevel(perLevel);
        public static SkillManager.Buff NewEliteBonus(EBuffId id) => new SkillManager.BooleanBuff { Id = id, BuffType = SkillManager.EBuffType.Elite };

        //Some bonuses are still in the list of their skill even though the game doesn't use them
        public static void AddBonus(this Skill skill, SkillManager.Buff bonus)
        {
            if (skill.Bonus(bonus.Id) == null) skill.Buffs = skill.Buffs.Append(bonus).ToArray();
        }

        //Keeps the bonus as it is, only the level it goes by changes
        public static void TakeBonus(this Skill skill, SkillManager.Buff bonus)
        {
            skill.Buffs = skill.Buffs.Where(buff => buff != null && buff.Id != bonus.Id).ToArray();
        }

        //Its XP only comes from GiveXp
        public static Skill AddAfter(this SkillManager manager, Skill previous, ESkillId id, IEnumerable<SkillManager.Buff> bonuses)
        {
            var action = new SkillManager.SkillAction().Factor(1f);
            var skill = new Skill(manager, id, previous.Class, new[] { action }, bonuses.ToArray());

            manager.Skills = manager.Skills.Append(skill).ToArray();
            List<Skill> shown = manager.DisplayList.ToList();
            shown.Insert(shown.FindIndex(s => s != null && s.Id == previous.Id) + 1, skill);
            manager.DisplayList = shown.ToArray();
            return skill;
        }

        //Goes through the same steps as any other XP: the rate for all skills, fatigue and the bonuses of the hideout
        public static void GiveXp(this Skill skill, float xp) => skill.Actions[0].Complete(xp);

        //The game only subscribes to the level ups of its own skills, which is what makes it notify the player
        public static void AnnounceLevelUp(this Skill skill) => skill.SkillManager.OnSkillLevelChangedField?.Invoke(skill);

        public static void SetIcon(ESkillId skill, Sprite icon) => EFTHardSettings.Instance.StaticIcons.SkillIdSprites[skill] = icon;

        public static void CopyIcon(EBuffId from, EBuffId to)
        {
            var icons = EFTHardSettings.Instance.StaticIcons.BuffIdSprites;
            icons[to] = icons[from];
        }
    }
}
