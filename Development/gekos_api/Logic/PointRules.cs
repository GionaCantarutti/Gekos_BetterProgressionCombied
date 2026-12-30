using System;

namespace gekos_api.Logic
{
    //How the skill points of a character differ from the usual ones because of its modifiers. Sent by the server
    public class PointRules
    {
        public float flatPoints { get; set; }
        public double pointsPerLevel { get; set; }
        //pointsPerLevel only counts the levels after this one
        public int sinceLevel { get; set; }
        //Levels below this one don't give anything
        public int firstLevel { get; set; } = 1;
        public double pointsPerLevelAfterFirst { get; set; }
        //Points can't bring a skill past the level of the PMC, and the ones that already did are given back
        public bool limitToPlayerLevel { get; set; }

        //Points that a character of this level has got in total
        public float Earned(int level, float usualPerLevel)
        {
            int counted = firstLevel > 1 ? Math.Max(0, level - firstLevel + 1) : level;
            return flatPoints + counted * usualPerLevel + Whole(pointsPerLevel * Math.Max(0, level - sinceLevel)) + Whole(pointsPerLevelAfterFirst * counted);
        }

        //Something like 1/3 three times can end up slightly below 1
        private static int Whole(double points) => (int)Math.Truncate(points + Math.Sign(points) * 1e-6);
    }
}
