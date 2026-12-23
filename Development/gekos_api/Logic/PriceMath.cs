using System;

namespace gekos_api.Logic
{
    public static class PriceMath
    {
        //Rounds to the closest whole amount, but never makes something worthless
        public static int Multiply(int amount, double multiplier)
        {
            return (int)Math.Clamp(Math.Round(amount * multiplier, MidpointRounding.AwayFromZero), 1, int.MaxValue);
        }
    }
}
