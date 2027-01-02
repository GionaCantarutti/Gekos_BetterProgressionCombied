using EFT;
using gekos_api.Features.Modifiers;
using gekos_api.Game;
using gekos_api.Game.Skills;
using gekos_api.Helpers;
using gekos_api.Logic;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace gekos_api.Features.SkillPoints
{
    //Skill points of the PMC that is currently logged in
    static class SkillPointsState
    {
        public static PointsConfig Config;
        private static SaveStore store;
        private static bool athletics;
        private static volatile bool serverIsBehind;

        //Never modified in place, it gets swapped out so that other threads can read it safely
        private static volatile Dictionary<ESkillId, float> allocatedPoints = new Dictionary<ESkillId, float>();

        public static void Initialize(PointsConfig config, bool athleticsEnabled)
        {
            Config = config;
            athletics = athleticsEnabled;
            store = new SaveStore(Path.Combine(Plugin.PluginFolder, "skill_levels_savedata.json"), m => Plugin.LogSource.LogWarning(m));
            PmcSkills.Loading += Load;
        }

        private static void Load(PmcSkills.Pmc pmc)
        {
            ProfileSave save = store.Load(pmc.Profile.Id);
            bool dirty = false;

            if (save != null && !save.BelongsTo(pmc.PrestigeLevel, pmc.RegistrationDate))
            {
                Plugin.LogSource.LogInfo("Prestige or profile wipe detected, allocated skill points have been reset");
                save = null;
            }

            if (save == null)
            {
                save = new ProfileSave { prestigeLevel = pmc.PrestigeLevel, registrationDate = pmc.RegistrationDate, athletics = athletics };
                dirty = true;
            }

            if (save.SwitchAthletics(athletics, nameof(ESkillId.Strength), Athletics.AthleticsSkill.ID.ToString()))
            {
                Plugin.LogSource.LogInfo("Athletics was turned on or off, the points spent on it or on Strength have been refunded");
                dirty = true;
            }

            var allocated = new Dictionary<ESkillId, float>();
            foreach (KeyValuePair<string, float> entry in save.skills)
            {
                if (!Enum.TryParse(entry.Key, out ESkillId id)) continue;
                float value = SkillMath.Sanitize(entry.Value);
                dirty |= value != entry.Value;
                allocated[id] = value;
            }

            allocatedPoints = allocated;
            CharacterModifiers.Update();
            dirty |= RefundForbidden(pmc.Profile);
            if (dirty) Persist(pmc);
            serverIsBehind = true;

            Plugin.LogSource.LogInfo("Skill points loaded for the current profile");
        }

        //After buying or removing one, or getting points from something other than a level
        public static void ModifiersChanged()
        {
            CharacterModifiers.Update();
            if (RefundForbidden(PmcSkills.Current.Profile)) Persist(PmcSkills.Current);
        }

        //Some modifiers don't allow skill points in certain skills, or only up to a level. Taking away points gives them back
        private static bool RefundForbidden(Profile profile)
        {
            var allowed = new Dictionary<ESkillId, float>(allocatedPoints);
            foreach (KeyValuePair<ESkillId, float> entry in allocatedPoints)
            {
                if (!profile.Skills.TryGetSkill(entry.Key, out Skill skill)) continue;
                allowed[entry.Key] = SkillMath.AllowedPoints(skill.NativeLevel(), entry.Value, CharacterModifiers.SkillCap(entry.Key, profile.Level()));
            }
            if (allowed.All(entry => entry.Value == allocatedPoints[entry.Key])) return false;

            Plugin.LogSource.LogInfo("A modifier limits some skills, the points that went past that have been refunded");
            allocatedPoints = allowed;
            return true;
        }

        private static void Persist(PmcSkills.Pmc pmc)
        {
            serverIsBehind = true;
            try
            {
                store.Save(pmc.Profile.Id, new ProfileSave
                {
                    prestigeLevel = pmc.PrestigeLevel,
                    registrationDate = pmc.RegistrationDate,
                    athletics = athletics,
                    skills = allocatedPoints.ToDictionary(p => p.Key.ToString(), p => p.Value)
                });
            }
            catch (Exception e)
            {
                Plugin.LogSource.LogError($"Failed to save allocated skill points: {e}");
            }
        }

        //The server calculates some bonuses by itself. Called every moment, so that putting many points into something only sends them once
        public static void UpdateServer()
        {
            if (!serverIsBehind || PmcSkills.Current == null) return;
            serverIsBehind = false;
            try
            {
                ConfigHandler.SendAllocatedPoints(allocatedPoints.ToDictionary(p => p.Key.ToString(), p => p.Value));
            }
            catch (Exception e)
            {
                Plugin.LogSource.LogError($"Failed to tell the server about the allocated skill points, they won't count for things like insurance prices: {e}");
            }
        }

        public static float Allocated(ESkillId skill) => allocatedPoints.TryGetValue(skill, out float value) ? value : 0;

        public static int AvailablePoints()
        {
            Profile profile = PmcSkills.Current?.Profile;
            if (profile == null) return 0;

            float spent = 0;
            foreach (KeyValuePair<ESkillId, float> entry in allocatedPoints)
            {
                int native = profile.Skills.TryGetSkill(entry.Key, out Skill skill) ? skill.NativeLevel() : 0;
                spent += SkillMath.Spent(native, entry.Value, Config.automaticallyRefundOverflows);
            }

            ModifiersInfo info = CharacterModifiers.Info;
            return SkillMath.Available(info.points.Earned(profile.Level(), Config.skillPointsPerLevel) + info.extraPoints - info.spentPoints, spent);
        }

        public static bool CanChangePoints(Skill skill) => !Characters.InRaid && PmcSkills.Owns(skill);

        public static bool CanAllocate(Skill skill)
        {
            if (!CanChangePoints(skill)) return false;

            int level = PmcSkills.Current.Profile.Level();
            int cap = Math.Min(SkillMath.AllocationCap(level, Config.limitToPlayerLevel, Config.playerLevelSkillCapMultiplier), CharacterModifiers.SkillCap(skill.Id, level));
            return SkillMath.CanAllocate(skill.NativeLevel(), Allocated(skill.Id), AvailablePoints(), cap);
        }

        public static bool CanDeallocate(Skill skill)
        {
            return CanChangePoints(skill) && Config.enableDeallocation && SkillMath.CanDeallocate(skill.NativeLevel(), Allocated(skill.Id));
        }

        public static bool TryAllocate(Skill skill)
        {
            if (!CanAllocate(skill)) return false;
            Set(skill.Id, Allocated(skill.Id) + 1);
            return true;
        }

        public static bool TryDeallocate(Skill skill)
        {
            if (!CanDeallocate(skill)) return false;
            Set(skill.Id, SkillMath.Deallocate(skill.NativeLevel(), Allocated(skill.Id)));
            return true;
        }

        private static void Set(ESkillId skill, float value)
        {
            allocatedPoints = new Dictionary<ESkillId, float>(allocatedPoints) { [skill] = value };
            Persist(PmcSkills.Current);
            PmcSkills.RecalculateBonuses();
        }
    }
}
