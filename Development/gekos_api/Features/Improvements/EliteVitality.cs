using EFT;
using gekos_api.Game;
using gekos_api.Helpers;
using gekos_api.Logic;
using System;
using UnityEngine;

namespace gekos_api.Features.Improvements
{
    //Regenerates health in raids like in the hideout. The elite bonus is from the base game, where it does next to nothing.
    //This only ever adds health, so it goes together with anything else that heals
    public class EliteVitality : MonoBehaviour
    {
        private const float INTERVAL = 1f;

        private static VitalityConfig config;

        private float sinceHealing;
        private bool reportedFailure;

        public EliteVitality(IntPtr pointer) : base(pointer) { }

        public static void Enable(VitalityConfig vitality)
        {
            config = vitality;
            Plugin.Instance.AddComponent<EliteVitality>();
        }

        private void Update()
        {
            sinceHealing += Time.deltaTime;
            if (sinceHealing < INTERVAL) return;
            float seconds = sinceHealing;
            sinceHealing = 0;

            try
            {
                Player player = Characters.InCurrentRaid();
                if (player == null || !player.Skills.VitalityBuffRegeneration.Value || player.IsBleeding()) return;

                Profile pmc = config.useHideoutBonuses ? Characters.Pmc() : null;
                float rate = Regeneration.PER_MINUTE / 60f;
                if (pmc != null) rate = Health.HideoutRegeneration(pmc, rate);
                player.AddHealth(Regeneration.Split(player.Limbs(), rate * Math.Max(0f, config.healingMultiplier) * seconds, config.focusOnHurtParts));
                reportedFailure = false;
            }
            catch (Exception e)
            {
                if (!reportedFailure) Hooks.Failed("regenerate health", e);
                reportedFailure = true;
            }
        }
    }
}
