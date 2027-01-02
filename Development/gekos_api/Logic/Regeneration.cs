using System;

namespace gekos_api.Logic
{
    public struct Limb
    {
        public float Health, Maximum;
        public bool Destroyed;

        public readonly float Missing => Destroyed ? 0f : Math.Max(0f, Maximum - Health);
    }

    //Splits healing between body parts. Kept free of any game types so that it can be tested on its own
    public static class Regeneration
    {
        //What a character regenerates in the hideout before any upgrades, in health per minute for the whole body
        public const float PER_MINUTE = 7.61f;

        //The bonuses of the hideout are in health per hour
        public static float PerSecond(float hideoutBonuses, float multiplier) => Math.Max(0f, (PER_MINUTE + hideoutBonuses / 60f) * multiplier) / 60f;

        //How much each one gets. If it isn't focused then every part gets the same and what healthy ones don't need is lost
        public static float[] Split(Limb[] limbs, float amount, bool focusOnHurtParts)
        {
            var healing = new float[limbs.Length];
            if (!focusOnHurtParts)
            {
                for (int i = 0; i < limbs.Length; i++) healing[i] = Math.Min(limbs[i].Missing, amount / limbs.Length);
                return healing;
            }

            //Whatever goes past the health of a part is split again between the others
            for (int round = 0; round < limbs.Length && amount > 0.0001f; round++)
            {
                int hurt = 0;
                for (int i = 0; i < limbs.Length; i++) if (limbs[i].Missing - healing[i] > 0.0001f) hurt++;
                if (hurt == 0) break;

                float share = amount / hurt;
                for (int i = 0; i < limbs.Length; i++)
                {
                    float given = Math.Min(share, limbs[i].Missing - healing[i]);
                    if (given <= 0f) continue;
                    healing[i] += given;
                    amount -= given;
                }
            }
            return healing;
        }
    }
}
