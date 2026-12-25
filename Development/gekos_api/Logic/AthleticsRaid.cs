using System;
using System.Collections.Generic;
using System.Globalization;

namespace gekos_api.Logic
{
    public struct AthleticsRates
    {
        public float PerMeterFromSpawn;
        public float PerMeterInCombat;
        public float PerVault;
        public float CombatSecondsAfterScavShots;
        public float CombatSecondsAfterPmcShots;
    }

    //Keeps track of what gives Athletics XP during one raid. Kept free of any game types so that it can be tested on its own.
    //Distance only counts when it makes a circle around the starting point grow, so running back and forth gives nothing.
    //The circle in combat starts where the shooting did, which makes flanking or running away the things that pay
    public class AthleticsRaid
    {
        //Nobody runs faster than this. Anything above is a teleport or the game freezing for a while
        private const float MAX_SPEED = 10f;
        //Both sides of a window have to count as the same spot
        private const float VAULT_SPOT_RADIUS = 3f;
        //XP is handed out in small lumps, because every time the game gets some it updates the UI and the skill's bonuses
        private const float MIN_PAYOUT = 0.05f;

        private struct Circle
        {
            public float X, Z, Radius;

            //Returns by how much it grew
            public float GrowTo(float x, float z)
            {
                float distance = MathF.Sqrt((x - X) * (x - X) + (z - Z) * (z - Z));
                float growth = Math.Max(0f, distance - Radius);
                Radius += growth;
                return growth;
            }
        }

        private readonly AthleticsRates rates;
        private readonly List<(float x, float y, float z)> vaultedSpots = new List<(float x, float y, float z)>();
        private Circle fromSpawn;
        private Circle combat;
        private float combatEnds = float.MinValue;
        private float lastMove;

        private float unpaid;
        private float metersFromSpawn;
        private float metersInCombat;
        private float secondsInCombat;

        public AthleticsRaid(AthleticsRates rates, float x, float z, float now)
        {
            this.rates = rates;
            fromSpawn = new Circle { X = x, Z = z };
            lastMove = now;
        }

        public bool InCombat(float now) => now < combatEnds;

        //onFoot is false while being driven around, which covers distance without any effort
        public void MoveTo(float x, float z, float now, bool onFoot)
        {
            float elapsed = Math.Max(0f, now - lastMove);
            float possible = elapsed * MAX_SPEED;
            lastMove = now;

            float growth = Math.Min(possible, fromSpawn.GrowTo(x, z));
            if (onFoot)
            {
                metersFromSpawn += growth;
                unpaid += growth * rates.PerMeterFromSpawn;
            }

            if (!InCombat(now)) return;
            secondsInCombat += elapsed;
            growth = Math.Min(possible, combat.GrowTo(x, z));
            if (onFoot)
            {
                metersInCombat += growth;
                unpaid += growth * rates.PerMeterInCombat;
            }
        }

        public void ShotAt(bool byPmc, float x, float z, float now)
        {
            //Combat goes on for as long as there's shooting, so the circle only starts over after it ended
            if (!InCombat(now)) combat = new Circle { X = x, Z = z };
            combatEnds = Math.Max(combatEnds, now + (byPmc ? rates.CombatSecondsAfterPmcShots : rates.CombatSecondsAfterScavShots));
        }

        public void Vaulted(float x, float y, float z)
        {
            foreach (var spot in vaultedSpots)
            {
                float dx = x - spot.x, dy = y - spot.y, dz = z - spot.z;
                if (dx * dx + dy * dy + dz * dz < VAULT_SPOT_RADIUS * VAULT_SPOT_RADIUS) return;
            }
            vaultedSpots.Add((x, y, z));
            unpaid += rates.PerVault;
        }

        //XP to give right now, 0 if there isn't enough of it yet
        public float TakeXp()
        {
            if (unpaid < MIN_PAYOUT) return 0f;
            float xp = unpaid;
            unpaid = 0f;
            return xp;
        }

        public string Summary()
        {
            float spawn = metersFromSpawn * rates.PerMeterFromSpawn;
            float fighting = metersInCombat * rates.PerMeterInCombat;
            float vaults = vaultedSpots.Count * rates.PerVault;
            return string.Create(CultureInfo.InvariantCulture,
                $"{metersFromSpawn:0} m away from spawn = {spawn:0.00} XP, {metersInCombat:0} m in {secondsInCombat:0} s of combat = {fighting:0.00} XP, {vaultedSpots.Count} vaults = {vaults:0.00} XP. Total {spawn + fighting + vaults:0.00} XP, before the skill rate of the game and fatigue");
        }
    }
}
