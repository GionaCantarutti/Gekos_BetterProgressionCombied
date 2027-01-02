using EFT;
using gekos_api.Game.Skills;
using System;
using System.Collections.Generic;
using System.Linq;

namespace gekos_api.Features
{
    //Sets of skills that all belong to the same character, such as the one in the menu and the one used in raid.
    //Game objects are wrapped on demand, so two references to the same one can only be told apart by their pointer.
    //A pointer can get reused once its object is gone, which is why the objects compared against are kept alive here
    class SkillCopies
    {
        //Way more than a character ever has at once
        private const int MAX = 16;

        //Oldest first
        private readonly List<SkillManager> copies = new List<SkillManager>();
        //Never modified in place, it gets swapped out so that other threads can read it safely
        private volatile HashSet<IntPtr> pointers = new HashSet<IntPtr>();

        //Returns false if it's already known
        public bool Add(SkillManager skills)
        {
            lock (copies)
            {
                if (skills == null || pointers.Contains(skills.Pointer)) return false;

                copies.Add(skills);
                if (copies.Count > MAX) copies.RemoveAt(0);
                pointers = new HashSet<IntPtr>(copies.Select(copy => copy.Pointer));
                return true;
            }
        }

        public void Clear()
        {
            lock (copies)
            {
                copies.Clear();
                pointers = new HashSet<IntPtr>();
            }
        }

        public List<SkillManager> ToList()
        {
            lock (copies) return copies.ToList();
        }

        //Called every time the game reads a level, so it has to be fast
        public bool Owns(Skill skill)
        {
            HashSet<IntPtr> known = pointers;
            return known.Count > 0 && skill.IsReal() && known.Contains(skill.OwnerPointer());
        }
    }
}
