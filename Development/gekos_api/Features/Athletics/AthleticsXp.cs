using EFT;
using gekos_api.Game;
using gekos_api.Game.Skills;
using gekos_api.Helpers;
using gekos_api.Logic;
using System;
using UnityEngine;

namespace gekos_api.Features.Athletics
{
    //Gives XP to Athletics during raids, see AthleticsRaid for the rules
    public class AthleticsXp : MonoBehaviour
    {
        private const float INTERVAL = 1f;

        private static AthleticsXpConfig config;
        private static AthleticsRaid raid;
        private static IntPtr raidPlayer;

        private float sinceCheck;
        private bool reportedFailure;

        public AthleticsXp(IntPtr pointer) : base(pointer) { }

        public static void Enable(AthleticsXpConfig xp)
        {
            config = xp;
            //Each source works without the others
            Hooks.Try("give XP to Athletics for vaulting", () =>
            {
                Hooks.Enable(new VaultHook());
                VaultHook.Vaulted += Vaulted;
            });
            Hooks.Try("give XP to Athletics for moving in combat", () =>
            {
                Hooks.Enable(new NearMissHook(), new HitHook());
                ShotsAtPlayer.Fired += ShotAt;
            });
        }

        private void Update()
        {
            sinceCheck += Time.deltaTime;
            if (sinceCheck < INTERVAL) return;
            sinceCheck = 0;

            try
            {
                Check();
                reportedFailure = false;
            }
            catch (Exception e)
            {
                Hooks.Failed("give XP to Athletics", e, ref reportedFailure);
            }
        }

        private static void Check()
        {
            Player player = Characters.InCurrentRaid();
            Skill skill = player != null ? AthleticsSkill.Of(player.Skills) : null;
            //Scav raids only count if Scavs have Athletics
            if (skill == null || !AthleticsSkill.HasOwnLevel(skill))
            {
                Finish();
                return;
            }

            Vector3 position = player.Position;
            if (raid == null || raidPlayer != player.Pointer)
            {
                Finish();
                raid = new AthleticsRaid(Rates(), position.x, position.z, Time.time);
                raidPlayer = player.Pointer;
                return;
            }

            raid.MoveTo(position.x, position.z, Time.time, !player.InVehicle());

            float xp = raid.TakeXp();
            if (xp > 0f) skill.GiveXp(xp);
        }

        private static void Finish()
        {
            if (raid == null) return;
            if (config.logAfterRaid) Plugin.LogSource.LogInfo($"Athletics in this raid: {raid.Summary()}");
            raid = null;
            raidPlayer = IntPtr.Zero;
        }

        private static void Vaulted(Player player)
        {
            if (raid == null || player.Pointer != raidPlayer) return;
            Vector3 position = player.Position;
            raid.Vaulted(position.x, position.y, position.z);
        }

        private static void ShotAt(IPlayer shooter)
        {
            if (raid == null) return;
            Vector3 position = Characters.InCurrentRaid()?.Position ?? Vector3.zero;
            if (position != Vector3.zero) raid.ShotAt(shooter.IsPmc(), position.x, position.z, Time.time);
        }

        private static AthleticsRates Rates() => new AthleticsRates
        {
            PerMeterFromSpawn = config.perMeterFromSpawn,
            PerMeterInCombat = config.perMeterInCombat,
            PerVault = config.perVault,
            CombatSecondsAfterScavShots = config.combatSecondsAfterScavShots,
            CombatSecondsAfterPmcShots = config.combatSecondsAfterPmcShots
        };
    }
}
