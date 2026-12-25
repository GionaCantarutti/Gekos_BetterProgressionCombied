using System;
using UnityEngine;

namespace gekos_api.Features.SkillPoints
{
    //Notices when a profile gets loaded or replaced
    public class ProfileWatcher : MonoBehaviour
    {
        private const float INTERVAL = .5f;

        private float sinceCheck;
        private bool reportedFailure;

        public ProfileWatcher(IntPtr pointer) : base(pointer) { }

        private void Update()
        {
            sinceCheck += Time.unscaledDeltaTime;
            if (sinceCheck < INTERVAL) return;
            sinceCheck = 0;

            try
            {
                SkillPointsState.Refresh();
                reportedFailure = false;
            }
            catch (Exception e)
            {
                if (!reportedFailure) Plugin.LogSource.LogError($"Failed to load skill points: {e}");
                reportedFailure = true;
            }
        }
    }
}
