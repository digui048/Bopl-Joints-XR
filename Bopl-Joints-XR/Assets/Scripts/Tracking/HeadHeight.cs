using UnityEngine;

namespace BoplJoints.Tracking
{
    /// <summary>
    /// Height of the player's head above the floor of the camera rig, smoothed to ignore small jitter.
    /// Works after teleporting because it is measured relative to the rig's tracking space.
    /// </summary>
    public class HeadHeight : MonoBehaviour
    {
        [SerializeField] private Transform centerEye;
        [SerializeField] private Transform trackingSpace;

        [Tooltip("How fast the smoothed height follows the real one (higher = less smoothing).")]
        [SerializeField] private float smoothing = 8f;

        private float smoothed;
        private bool hasValue;

        /// <summary>Smoothed head height in metres.</summary>
        public float Current => hasValue ? smoothed : Raw;

        /// <summary>Unsmoothed head height in metres.</summary>
        public float Raw => SimulatedHeight >= 0f ? SimulatedHeight : centerEye.position.y - trackingSpace.position.y;

        /// <summary>Position of the eyes in the world.</summary>
        public Vector3 EyePosition => centerEye.position;

        /// <summary>Height of the real floor in the world.</summary>
        public float FloorHeight => trackingSpace.position.y;

        /// <summary>Override for tests in the Editor without a headset. Negative = use the headset.</summary>
        public float SimulatedHeight { get; set; } = -1f;

        private void Update()
        {
            float target = Raw;
            if (!hasValue)
            {
                smoothed = target;
                hasValue = true;
                return;
            }
            smoothed = Mathf.Lerp(smoothed, target, 1f - Mathf.Exp(-smoothing * Time.deltaTime));
        }
    }
}
