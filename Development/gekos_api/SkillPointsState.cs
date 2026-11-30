using EFT;
using gekos_api.Helpers;
using gekos_api.Logic;
using SPT.Reflection.Utils;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;

namespace gekos_api
{
    //Skill points of the PMC that is currently logged in, and which skills they apply to
    static class SkillPointsState
    {
        private class Active
        {
            public Profile Profile;
            public int PrestigeLevel;
            public int RegistrationDate;
            //Never modified in place, it gets swapped out so that other threads can read it safely
            public Dictionary<ESkillId, float> Allocated;
        }

        private class Owner
        {
            public string ProfileId;
        }

        private static volatile Active active;
        public static PointsConfig Config;
        private static SaveStore store;

        //Remembers which profile each set of skills was built for
        private static readonly ConditionalWeakTable<SkillManager, Owner> owners = new ConditionalWeakTable<SkillManager, Owner>();
        //Other live sets of skills belonging to the PMC, such as the copy used in raid
        private static readonly List<WeakReference<SkillManager>> copies = new List<WeakReference<SkillManager>>();

        public static void Initialize(PointsConfig config)
        {
            Config = config;
            store = new SaveStore(Path.Combine(Plugin.PluginFolder, "skill_levels_savedata.json"), m => Plugin.LogSource.LogWarning(m));
        }

        //Loads the points of the logged in PMC whenever the profile changes
        public static void Refresh()
        {
            Profile profile = ModUtils.GetPlayerProfile();
            if (profile == null) return;

            Active current = active;
            if (current != null
                && ReferenceEquals(current.Profile, profile)
                && current.PrestigeLevel == profile.Info.PrestigeLevel
                && current.RegistrationDate == profile.Info.RegistrationDate)
            {
                return;
            }

            Activate(profile);
        }

        private static void Activate(Profile profile)
        {
            int prestige = profile.Info.PrestigeLevel;
            int registration = profile.Info.RegistrationDate;

            ProfileSave save = store.Load(profile.Id);
            bool dirty = false;

            if (save != null && !save.BelongsTo(prestige, registration))
            {
                Plugin.LogSource.LogInfo("Prestige or profile wipe detected, allocated skill points have been reset");
                save = null;
            }

            if (save == null)
            {
                save = new ProfileSave { prestigeLevel = prestige, registrationDate = registration };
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

            active = new Active { Profile = profile, PrestigeLevel = prestige, RegistrationDate = registration, Allocated = allocated };
            if (dirty) Persist(active);

            Plugin.LogSource.LogInfo("Skill points loaded for the current profile");
            UpdateAllBuffs();
        }

        private static void Persist(Active state)
        {
            try
            {
                store.Save(state.Profile.Id, new ProfileSave
                {
                    prestigeLevel = state.PrestigeLevel,
                    registrationDate = state.RegistrationDate,
                    skills = state.Allocated.ToDictionary(p => p.Key.ToString(), p => p.Value)
                });
            }
            catch (Exception e)
            {
                Plugin.LogSource.LogError($"Failed to save allocated skill points: {e}");
            }
        }

        //Called for every profile the game builds, bots and Scavs included
        public static void Register(Profile profile)
        {
            if (profile?.Skills == null || string.IsNullOrEmpty(profile.Id)) return;

            owners.GetValue(profile.Skills, _ => new Owner { ProfileId = profile.Id });

            Active current = active;
            if (current == null || current.Profile.Id != profile.Id) return;

            lock (copies)
            {
                copies.RemoveAll(c => !c.TryGetTarget(out _));
                copies.Add(new WeakReference<SkillManager>(profile.Skills));
            }
            //The bonuses calculated while the profile was being built don't include the allocated points yet
            UpdateBuffs(profile.Skills);
        }

        //True if the skills belong to the PMC that is logged in
        public static bool IsOwned(Skill skill)
        {
            Active current = active;
            if (current == null || skill == null || skill is FakeSkill) return false;

            SkillManager manager = skill.SkillManager;
            if (manager == null) return false;
            if (ReferenceEquals(manager, current.Profile.Skills)) return true;

            return owners.TryGetValue(manager, out Owner owner) && owner.ProfileId == current.Profile.Id;
        }

        public static float Allocated(ESkillId skill)
        {
            Active current = active;
            return current != null && current.Allocated.TryGetValue(skill, out float value) ? value : 0;
        }

        public static int NativeLevel(BaseSkill skill)
        {
            return skill.GetLevelForValue(skill.ClampCurrent(skill.Current));
        }

        public static int AvailablePoints()
        {
            Active current = active;
            if (current == null) return 0;

            float spent = 0;
            foreach (KeyValuePair<ESkillId, float> entry in current.Allocated)
            {
                int native = current.Profile.Skills.TryGetSkill(entry.Key, out Skill skill) ? NativeLevel(skill) : 0;
                spent += SkillMath.Spent(native, entry.Value, Config.automaticallyRefundOverflows);
            }

            return SkillMath.Available(current.Profile.Info.Level * Config.skillPointsPerLevel, spent);
        }

        public static bool CanChangePoints(Skill skill)
        {
#pragma warning disable CS0618 //The game marks it as obsolete but offers no replacement
            return !InGameStatus.InRaid && IsOwned(skill);
#pragma warning restore CS0618
        }

        public static bool CanAllocate(Skill skill)
        {
            return CanChangePoints(skill) && SkillMath.CanAllocate(NativeLevel(skill), Allocated(skill.Id), AvailablePoints());
        }

        public static bool CanDeallocate(Skill skill)
        {
            return CanChangePoints(skill) && Config.enableDeallocation && SkillMath.CanDeallocate(NativeLevel(skill), Allocated(skill.Id));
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
            Set(skill.Id, SkillMath.Deallocate(NativeLevel(skill), Allocated(skill.Id)));
            return true;
        }

        private static void Set(ESkillId skill, float value)
        {
            Active current = active;
            current.Allocated = new Dictionary<ESkillId, float>(current.Allocated) { [skill] = value };
            Persist(current);
            UpdateAllBuffs();
        }

        //Recalculates the bonuses of every set of skills the PMC currently has
        private static void UpdateAllBuffs()
        {
            Active current = active;
            if (current == null) return;

            UpdateBuffs(current.Profile.Skills);

            List<SkillManager> others = new List<SkillManager>();
            lock (copies)
            {
                foreach (WeakReference<SkillManager> copy in copies)
                {
                    if (copy.TryGetTarget(out SkillManager manager)) others.Add(manager);
                }
            }

            foreach (SkillManager manager in others)
            {
                if (!ReferenceEquals(manager, current.Profile.Skills) && owners.TryGetValue(manager, out Owner owner) && owner.ProfileId == current.Profile.Id)
                {
                    UpdateBuffs(manager);
                }
            }
        }

        private static void UpdateBuffs(SkillManager manager)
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
                    Plugin.LogSource.LogError($"Failed to update the bonuses of {skill.Id}: {e}");
                }
            }
        }
    }
}
