using BoplJoints.Exercises;
using UnityEngine;

namespace BoplJoints.Tracking
{
    /// <summary>
    /// Detects the chair exercise movement from the head height and tells the pace guide where the player is:
    /// low enough to touch the chair, or standing again. Uses two thresholds so small wobbles do not count.
    /// </summary>
    public class RepetitionTracker : MonoBehaviour
    {
        [SerializeField] private HeadHeight head;
        [SerializeField] private PaceGuide guide;

        [Tooltip("The player counts as down when the head is at most this far above the touch height (m).")]
        [SerializeField] private float downTolerance = 0.05f;

        [Tooltip("The player counts as standing when the head is at most this far below the standing height (m).")]
        [SerializeField] private float upTolerance = 0.07f;

        private float standing;
        private float touch;
        private bool isDown;

        public bool IsTracking { get; private set; }
        public float StandingHeight => standing;
        public float TouchHeight => touch;
        /// <summary>The player is standing up straight (only while tracking).</summary>
        public bool IsStanding => IsTracking && head.Current >= standing - upTolerance;

        /// <summary>
        /// Starts tracking with the saved calibration, or with an estimate from the current height if there is none.
        /// Also places the guide markers at the same heights.
        /// </summary>
        public void Begin()
        {
            if (PlayerCalibration.IsCalibrated)
            {
                standing = PlayerCalibration.StandingHeight;
                touch = PlayerCalibration.TouchHeight;
            }
            else
            {
                standing = Mathf.Max(head.Current, 1.0f);
                touch = standing * PlayerCalibration.DefaultSeatedRatio + PlayerCalibration.TouchMargin;
            }
            guide.SetHeights(standing, touch);
            isDown = false;
            IsTracking = true;
        }

        public void Stop() => IsTracking = false;

        private void Update()
        {
            if (!IsTracking || guide.CurrentPhase == PaceGuide.Phase.Idle) return;
            float h = head.Current;

            if (!isDown && h <= touch + downTolerance)
            {
                isDown = true;
                guide.PlayerReachedBottom();
            }
            else if (isDown && h >= standing - upTolerance)
            {
                isDown = false;
                guide.PlayerReachedTop();
            }
        }
    }
}
