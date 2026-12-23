using EFT;
using gekos_api.Helpers;
using gekos_api.Logic;
using gekos_api.Patches;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace gekos_api
{
    //Skill points of the PMC that is currently logged in, and which skills they apply to
    static class SkillPointsState
    {
        private class Active
        {
            public Profile Profile;
            public IntPtr SkillsPointer;
            public int PrestigeLevel;
            public int RegistrationDate;
            //Never modified in place, it gets swapped out so that other threads can read it safely
            public Dictionary<ESkillId, float> Allocated;
        }

        private static volatile Active active;
        public static PointsConfig Config;
        private static SaveStore store;

        //Game objects are wrapped on demand, so two references to the same one can only be told apart by their pointer.
        //A pointer can get reused once its object is gone, which is why the objects compared against are kept alive here

        //Way more than the PMC ever has at once, there's one for the menu and one for the raid
        private const int MAX_COPIES = 16;
        //Other sets of skills belonging to the PMC, such as the copy used in raid. Oldest first
        private static readonly List<SkillManager> copies = new List<SkillManager>();
        //Never modified in place, just like the allocated points
        private static volatile HashSet<IntPtr> copyPointers = new HashSet<IntPtr>();
        //Profiles built before it's known which one is the player's
        private static readonly List<Profile> undecided = new List<Profile>();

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
                && current.Profile.Pointer == profile.Pointer
                && current.PrestigeLevel == Prestige(profile)
                && current.RegistrationDate == profile.Info.RegistrationDate)
            {
                return;
            }

            Activate(profile);
        }

        //The level is stored per game mode, and SPT uses the PvE one. SelectedPrestigeLevel must not be used here:
        //the player can switch which mode's prestige is on display, and that would reset the points
        private static int Prestige(Profile profile)
        {
            return Math.Max(profile.Info.GetPrestigeLevel(EGameMode.Pve), profile.Info.GetPrestigeLevel(EGameMode.Regular));
        }

        private static void Activate(Profile profile)
        {
            int prestige = Prestige(profile);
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

            string previousId = active?.Profile.Id;
            active = new Active { Profile = profile, SkillsPointer = profile.Skills.Pointer, PrestigeLevel = prestige, RegistrationDate = registration, Allocated = allocated };
            if (dirty) Persist(active);

            lock (copies)
            {
                if (previousId != null && previousId != profile.Id)
                {
                    copies.Clear();
                    copyPointers = new HashSet<IntPtr>();
                }
                foreach (Profile other in undecided)
                {
                    if (other.Id == profile.Id) AddCopy(other.Skills);
                }
                undecided.Clear();
            }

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

            lock (copies)
            {
                Active current = active;
                if (current == null)
                {
                    undecided.Add(profile);
                    return;
                }
                if (current.Profile.Id != profile.Id) return;

                AddCopy(profile.Skills);
            }
            //The bonuses calculated while the profile was being built don't include the allocated points yet
            UpdateBuffs(profile.Skills);
        }

        private static void AddCopy(SkillManager skills)
        {
            if (skills == null || copyPointers.Contains(skills.Pointer)) return;

            copies.Add(skills);
            if (copies.Count > MAX_COPIES) copies.RemoveAt(0);
            copyPointers = new HashSet<IntPtr>(copies.Select(c => c.Pointer));
        }

        //True if the skills belong to the PMC that is logged in
        public static bool IsOwned(Skill skill)
        {
            Active current = active;
            if (current == null || skill == null || skill is FakeSkill) return false;

            SkillManager manager = skill.SkillManager;
            if (manager == null) return false;
            return manager.Pointer == current.SkillsPointer || copyPointers.Contains(manager.Pointer);
        }

        public static float Allocated(ESkillId skill)
        {
            Active current = active;
            return current != null && current.Allocated.TryGetValue(skill, out float value) ? value : 0;
        }

        public static int NativeLevel(BaseSkill skill)
        {
            bool previous = LevelMode.Native;
            LevelMode.Native = true;
            try
            {
                return skill.GetLevelForValue(skill.ClampCurrent(skill.Current));
            }
            finally
            {
                LevelMode.Native = previous;
            }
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
            if (!CanChangePoints(skill)) return false;

            int cap = SkillMath.AllocationCap(active.Profile.Info.Level, Config.limitToPlayerLevel, Config.playerLevelSkillCapMultiplier);
            return SkillMath.CanAllocate(NativeLevel(skill), Allocated(skill.Id), AvailablePoints(), cap);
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

            List<SkillManager> others;
            lock (copies)
            {
                others = copies.Where(c => c.Pointer != current.SkillsPointer).ToList();
            }

            foreach (SkillManager manager in others) UpdateBuffs(manager);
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
