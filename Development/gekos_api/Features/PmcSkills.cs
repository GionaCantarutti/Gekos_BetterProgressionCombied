using EFT;
using gekos_api.Game;
using gekos_api.Game.Skills;
using System;
using System.Collections.Generic;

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

        //Other sets of skills belonging to the PMC, such as the copy used in raid
        private static readonly SkillCopies copies = new SkillCopies();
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

            lock (undecided)
            {
                if (previousId != null && previousId != profile.Id) copies.Clear();
                foreach (Profile other in undecided)
                {
                    if (other.Id == profile.Id) copies.Add(other.Skills);
                }
                undecided.Clear();
            }

            RecalculateBonuses();
        }

        //Called for every profile the game builds, bots and Scavs included
        private static void Register(Profile profile)
        {
            if (profile?.Skills == null || string.IsNullOrEmpty(profile.Id)) return;

            lock (undecided)
            {
                Pmc known = current;
                if (known == null)
                {
                    undecided.Add(profile);
                    return;
                }
                if (known.Profile.Id != profile.Id) return;

                copies.Add(profile.Skills);
            }
            //The bonuses calculated while the profile was being built went by the levels of a character that isn't the PMC
            profile.Skills.RecalculateBonuses();
        }

        //True if the skill belongs to the PMC that is logged in
        public static bool Owns(Skill skill)
        {
            Pmc known = current;
            return known != null && skill.IsReal() && (skill.OwnerPointer() == known.SkillsPointer || copies.Owns(skill));
        }

        //Recalculates the bonuses of every set of skills the PMC currently has
        public static void RecalculateBonuses()
        {
            Pmc known = current;
            if (known == null) return;

            known.Profile.Skills.RecalculateBonuses();

            foreach (SkillManager other in copies.ToList())
            {
                if (other.Pointer != known.SkillsPointer) other.RecalculateBonuses();
            }
        }
    }
}
