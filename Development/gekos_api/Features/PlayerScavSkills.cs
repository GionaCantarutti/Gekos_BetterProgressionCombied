using EFT;
using gekos_api.Game;
using gekos_api.Game.Skills;
using System;
using System.Collections.Generic;
using System.Linq;

namespace gekos_api.Features
{
    //Tells the skills of the player's own Scav apart from the ones of bots, the same way PmcSkills does for the PMC
    static class PlayerScavSkills
    {
        //There's one for the menu and one for the raid. A new Scav gets generated after every Scav raid
        private const int MAX_COPIES = 16;
        //Kept alive so that their pointers can't be reused. Oldest first
        private static readonly List<SkillManager> copies = new List<SkillManager>();
        //Never modified in place, it gets swapped out so that other threads can read it safely
        private static volatile HashSet<IntPtr> pointers = new HashSet<IntPtr>();
        private static volatile string scavId;

        public static bool Enabled { get; private set; }

        //Only does something after PmcSkills is enabled too, that's where the hooks come from
        public static void Enable()
        {
            if (Enabled) return;
            ProfileCreatedHook.Created += Register;
            Enabled = true;
        }

        //The Scav in the menu is known from the session, and its ID is how the one in raid gets recognised
        public static void Refresh()
        {
            Profile scav = Characters.PlayerScav();
            if (scav?.Skills == null || string.IsNullOrEmpty(scav.Id)) return;

            scavId = scav.Id;
            Add(scav.Skills);
        }

        private static void Register(Profile profile)
        {
            if (profile?.Skills != null && scavId != null && profile.Id == scavId) Add(profile.Skills);
        }

        private static void Add(SkillManager skills)
        {
            lock (copies)
            {
                if (pointers.Contains(skills.Pointer)) return;

                copies.Add(skills);
                if (copies.Count > MAX_COPIES) copies.RemoveAt(0);
                pointers = new HashSet<IntPtr>(copies.Select(c => c.Pointer));
            }
            //Until now they went by the levels that bots use
            skills.RecalculateBonuses();
        }

        public static bool Owns(Skill skill)
        {
            HashSet<IntPtr> known = pointers;
            if (known.Count == 0 || !skill.IsReal()) return false;

            IntPtr owner = skill.OwnerPointer();
            return owner != IntPtr.Zero && known.Contains(owner);
        }
    }
}
