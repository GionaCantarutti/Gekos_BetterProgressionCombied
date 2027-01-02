using EFT;

namespace gekos_api.Features
{
    //Tells the skills of the player, as a PMC or as a Scav, apart from the ones of bots
    static class PlayerSkills
    {
        public static void Enable()
        {
            PmcSkills.Enable();
            PlayerScavSkills.Enable();
        }

        public static bool Owns(Skill skill) => PmcSkills.Owns(skill) || PlayerScavSkills.Owns(skill);
    }
}
