using System;

namespace gekos_api.Logic
{
    //Rules of the skill point system. Kept free of any game types so that it can be tested on its own.
    //"native" is the level the skill reached on its own, "allocated" the points the player put into it
    public static class SkillMath
    {
        public const int MaxLevel = 51;

        //Level the game gets to see. Native levels plus allocated points never go past the cap
        public static int EffectiveLevel(int native, float allocated)
        {
            return Math.Min(MaxLevel, native + (int)Math.Floor(allocated));
        }

        //How many of the allocated points go past the level cap, and are therefore doing nothing
        public static float Overflow(int native, float allocated)
        {
            float past = native + (float)Math.Floor(allocated) - MaxLevel;
            return Math.Max(0f, Math.Min(past, allocated));
        }

        //Points counted as spent on a skill. With refunds on, the ones past the cap are handed back
        public static float Spent(int native, float allocated, bool refundOverflows)
        {
            return refundOverflows ? allocated - Overflow(native, allocated) : allocated;
        }

        public static int Available(float earned, float spent)
        {
            return (int)Math.Floor(Math.Max(0f, earned - spent));
        }

        //Highest level a skill can be brought to by allocating points. Levelling it up naturally can go past this
        public static int AllocationCap(int playerLevel, bool limitToPlayerLevel, float multiplier)
        {
            if (!limitToPlayerLevel) return MaxLevel;
            return (int)Math.Floor(Math.Clamp(playerLevel * multiplier, 0f, MaxLevel));
        }

        public static bool CanAllocate(int native, float allocated, int available, int cap)
        {
            return available >= 1 && native + (int)Math.Floor(allocated) < cap;
        }

        //How many of the allocated points can stay if they can't bring the skill past the cap
        public static float AllowedPoints(int native, float allocated, int cap)
        {
            if (cap >= MaxLevel || native + (int)Math.Floor(allocated) <= cap) return allocated;
            return Math.Min(allocated, Math.Max(0, cap - native));
        }

        public static bool CanDeallocate(int native, float allocated)
        {
            //A natively maxed skill can't be lowered
            return allocated > 0 && native < MaxLevel;
        }

        //Allocation left after pressing the minus button. Points past the cap are dropped first so that
        //a single press always lowers the level by one
        public static float Deallocate(int native, float allocated)
        {
            if (!CanDeallocate(native, allocated)) return allocated;
            return Math.Max(0f, allocated - Overflow(native, allocated) - 1);
        }

        //Multiplies only what was gained on top of the starting value
        public static float MultiplyGain(float start, float value, float multiplier)
        {
            return start + (value - start) * Math.Max(0f, multiplier);
        }

        //Repairs values that could be found in a damaged or hand edited save
        public static float Sanitize(float allocated)
        {
            if (float.IsNaN(allocated) || float.IsInfinity(allocated)) return 0;
            return Math.Max(0f, allocated);
        }

        //Time taken by a magazine action. Speed bonuses divide it, so it approaches zero without ever reaching it.
        //Modifier and bonus are percentages
        public static float MagazineActionTime(float baseTime, float magazineModifier, float speedBonus)
        {
            float modifier = Math.Max(0.1f, 1f + magazineModifier / 100f);
            float speed = Math.Max(0.1f, 1f + speedBonus / 100f);
            return baseTime * modifier / speed;
        }

        //The game computes baseTime * (100 - bonus + modifier) / 100. This gets the bonus back out of that
        //result and applies it with our formula instead
        public static float ConvertVanillaMagazineTime(float vanillaTime, float baseTime, float magazineModifier)
        {
            if (baseTime <= 0) return Math.Max(0f, vanillaTime);
            float bonus = 100f + magazineModifier - vanillaTime / baseTime * 100f;
            return MagazineActionTime(baseTime, magazineModifier, bonus);
        }

        //Bonus that makes the game's own formula, baseTime * (100 - bonus + modifier) / 100, result in our time
        public static float EquivalentVanillaBonus(float magazineModifier, float speedBonus)
        {
            return 100f + magazineModifier - 100f * MagazineActionTime(1f, magazineModifier, speedBonus);
        }
    }
}
