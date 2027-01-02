using System;
using UnityEngine;

namespace gekos_api.Features
{
    //Notices when a profile gets loaded or replaced
    public class ProfileWatcher : MonoBehaviour
    {
        private const float INTERVAL = .5f;
        private const float SHOP_INTERVAL = .1f; //Follows the editor of Seasonal Character

        private float sinceShop;
        private float sinceCheck;
        private bool reportedFailure;

        public ProfileWatcher(IntPtr pointer) : base(pointer) { }

        private void Update()
        {
            Game.Modifiers.Glow.Breathe();

            sinceShop += Time.unscaledDeltaTime;
            if (sinceShop >= SHOP_INTERVAL)
            {
                sinceShop = 0;
                Modifiers.ModifierShop.Refresh();
            }

            sinceCheck += Time.unscaledDeltaTime;
            if (sinceCheck < INTERVAL) return;
            sinceCheck = 0;

            try
            {
                PmcSkills.Refresh();
                if (PlayerScavSkills.Enabled) PlayerScavSkills.Refresh();
                SkillPoints.SkillPointsState.UpdateServer();
                SkillPoints.SkillCoins.Refresh();
                SkillPoints.PointsNumbers.Refresh();
                reportedFailure = false;
            }
            catch (Exception e)
            {
                if (!reportedFailure) Plugin.LogSource.LogError($"Failed to load the skills of the current profile: {e}");
                reportedFailure = true;
            }
        }
    }
}
