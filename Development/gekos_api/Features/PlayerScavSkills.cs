using EFT;
using gekos_api.Game;
using gekos_api.Game.Skills;

namespace gekos_api.Features
{
    //Tells the skills of the player's own Scav apart from the ones of bots, the same way PmcSkills does for the PMC
    static class PlayerScavSkills
    {
        //There's one for the menu and one for the raid. A new Scav gets generated after every Scav raid
        private static readonly SkillCopies copies = new SkillCopies();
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
            if (!copies.Add(skills)) return;
            //Until now they went by the levels that bots use
            skills.RecalculateBonuses();
        }

        public static bool Owns(Skill skill) => copies.Owns(skill);
    }
}
