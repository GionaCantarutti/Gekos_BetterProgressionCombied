using gekos_api.Game;
using gekos_api.Logic;

namespace gekos_api.Features
{
    //The game subtracts the Mag Drills bonus from the time magazine actions take, so a high enough bonus
    //makes them take no time or even a negative one. This makes the bonus divide the time instead
    static class MagazineSpeed
    {
        public static void Enable()
        {
            LoadMagazineHook.Time = SkillMath.ConvertVanillaMagazineTime;
            UnloadMagazineHook.Time = SkillMath.ConvertVanillaMagazineTime;
            //The bonus that makes the game's formula give the time we want
            CheckMagazineHook.Bonus = SkillMath.EquivalentVanillaBonus;

            Hooks.Enable(new LoadMagazineHook(), new UnloadMagazineHook(), new CheckMagazineHook());
        }
    }
}
