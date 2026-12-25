using System;

namespace gekos_api.Logic
{
    public static class InertiaMath
    {
        //Inertia goes from 0 to 1. With the elite bonus there's none at all until the first overweight threshold,
        //and from there it comes back gradually until only the normal reduction is left at the last one
        public static float Reduce(float inertia, float reduction, bool elite, float weight, float overweightStart, float overweightEnd)
        {
            float result = inertia * Math.Clamp(1f - reduction, 0f, 1f);
            return elite ? result * InverseLerp(overweightStart, overweightEnd, weight) : result;
        }

        //The game calculates inertia as how far the weight is between two limits. This is the upper limit that gives
        //the wanted inertia, with the lower one being 0 and the curve being linear
        public static float LimitFor(float weight, float inertia)
        {
            return inertia > 0.0001f ? weight / inertia : float.MaxValue;
        }

        private static float InverseLerp(float from, float to, float value)
        {
            if (to <= from) return value >= to ? 1f : 0f;
            return Math.Clamp((value - from) / (to - from), 0f, 1f);
        }
    }
}
