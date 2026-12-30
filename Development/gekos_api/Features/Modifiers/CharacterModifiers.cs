using EFT;
using gekos_api.Features.Athletics;
using gekos_api.Helpers;
using gekos_api.Logic;
using System;
using System.Collections.Generic;

namespace gekos_api.Features.Modifiers
{
    //What the server says about the modifiers of the PMC that is currently logged in
    static class CharacterModifiers
    {
        public static ModifiersInfo Info { get; private set; } = new ModifiersInfo();

        private static HashSet<ESkillId> blocked = new HashSet<ESkillId>();
        private static Dictionary<ESkillId, int> capped = new Dictionary<ESkillId, int>();

        //False if the server didn't answer. What's known from before stays, points shouldn't be handed out or taken away because of that
        public static bool Update()
        {
            try
            {
                Use(ConfigHandler.GetModifiers());
                return true;
            }
            catch (Exception e)
            {
                Plugin.LogSource.LogError($"The server didn't say which modifiers there are: {e.Message}");
                return false;
            }
        }

        private static void Use(ModifiersInfo info)
        {
            var newBlocked = new HashSet<ESkillId>();
            foreach (string name in info.blockedSkills)
            {
                if (Enum.TryParse(name, out ESkillId id)) newBlocked.Add(id);
            }
            var newCapped = new Dictionary<ESkillId, int>();
            foreach (KeyValuePair<string, int> cap in info.cappedSkills)
            {
                if (Enum.TryParse(cap.Key, out ESkillId id)) newCapped[id] = cap.Value;
            }

            Info = info;
            blocked = newBlocked;
            capped = newCapped;
        }

        //Highest level that skill points can bring a skill to
        public static int SkillCap(ESkillId skill, int playerLevel)
        {
            //Seasons don't know about Athletics, which used to be a part of Strength
            if (skill == AthleticsSkill.ID) skill = ESkillId.Strength;

            if (blocked.Contains(skill)) return 0;
            int cap = capped.TryGetValue(skill, out int level) ? level : SkillMath.MaxLevel;
            return Info.points.limitToPlayerLevel ? Math.Min(cap, playerLevel) : cap;
        }
    }
}
