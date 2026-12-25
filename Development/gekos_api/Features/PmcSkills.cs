using EFT;
using gekos_api.Game;
using gekos_api.Game.Skills;
using System;
using System.Collections.Generic;
using System.Linq;

namespace gekos_api.Features
{
    //Keeps track of the PMC that is logged in and tells its skills apart from the ones of Scavs and bots
    static class PmcSkills
    {
        public class Pmc
        {
            public Profile Profile;
            public IntPtr SkillsPointer;
            public int PrestigeLevel;
            public int RegistrationDate;
        }

        private static volatile Pmc current;
        public static Pmc Current => current;

        //The profile has been loaded or replaced, and its skills are about to be recalculated
        public static event Action<Pmc> Loading;

        //Game objects are wrapped on demand, so two references to the same one can only be told apart by their pointer.
        //A pointer can get reused once its object is gone, which is why the objects compared against are kept alive here

        //Way more than the PMC ever has at once, there's one for the menu and one for the raid
        private const int MAX_COPIES = 16;
        //Other sets of skills belonging to the PMC, such as the copy used in raid. Oldest first
        private static readonly List<SkillManager> copies = new List<SkillManager>();
        //Never modified in place, it gets swapped out so that other threads can read it safely
        private static volatile HashSet<IntPtr> copyPointers = new HashSet<IntPtr>();
        //Profiles built before it's known which one is the player's
        private static readonly List<Profile> undecided = new List<Profile>();

        public static bool Enabled { get; private set; }

        //More than one feature needs this, only the first call does something
        public static void Enable()
        {
            if (Enabled) return;
            Hooks.Enable(new ProfileCreatedHook(), new LevelReadHook());
            ProfileCreatedHook.Created += Register;
            Enabled = true;
        }

        public static void Refresh()
        {
            Profile profile = Characters.Pmc();
            if (profile == null) return;

            Pmc known = current;
            if (known != null
                && known.Profile.Pointer == profile.Pointer
                && known.PrestigeLevel == profile.Prestige()
                && known.RegistrationDate == profile.RegistrationDate())
            {
                return;
            }

            Activate(profile);
        }

        private static void Activate(Profile profile)
        {
            var pmc = new Pmc
            {
                Profile = profile,
                SkillsPointer = profile.Skills.Pointer,
                PrestigeLevel = profile.Prestige(),
                RegistrationDate = profile.RegistrationDate()
            };
            Loading?.Invoke(pmc);

            string previousId = current?.Profile.Id;
            current = pmc;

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

            RecalculateBonuses();
        }

        //Called for every profile the game builds, bots and Scavs included
        private static void Register(Profile profile)
        {
            if (profile?.Skills == null || string.IsNullOrEmpty(profile.Id)) return;

            lock (copies)
            {
                Pmc known = current;
                if (known == null)
                {
                    undecided.Add(profile);
                    return;
                }
                if (known.Profile.Id != profile.Id) return;

                AddCopy(profile.Skills);
            }
            //The bonuses calculated while the profile was being built went by the levels of a character that isn't the PMC
            profile.Skills.RecalculateBonuses();
        }

        private static void AddCopy(SkillManager skills)
        {
            if (skills == null || copyPointers.Contains(skills.Pointer)) return;

            copies.Add(skills);
            if (copies.Count > MAX_COPIES) copies.RemoveAt(0);
            copyPointers = new HashSet<IntPtr>(copies.Select(c => c.Pointer));
        }

        //True if the skill belongs to the PMC that is logged in
        public static bool Owns(Skill skill)
        {
            Pmc known = current;
            if (known == null || !skill.IsReal()) return false;

            IntPtr owner = skill.OwnerPointer();
            return owner != IntPtr.Zero && (owner == known.SkillsPointer || copyPointers.Contains(owner));
        }

        //Recalculates the bonuses of every set of skills the PMC currently has
        public static void RecalculateBonuses()
        {
            Pmc known = current;
            if (known == null) return;

            known.Profile.Skills.RecalculateBonuses();

            List<SkillManager> others;
            lock (copies)
            {
                others = copies.Where(c => c.Pointer != known.SkillsPointer).ToList();
            }

            foreach (SkillManager manager in others) manager.RecalculateBonuses();
        }
    }
}
