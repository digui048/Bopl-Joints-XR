using BoplJoints.Tracking;
using UnityEngine;
using UnityEngine.Serialization;

namespace BoplJoints.Heist
{
    /// <summary>
    /// The lasers and cameras of the museum. Each player gets them at their own height: they pass under them by
    /// going down a bit more than half of the movement, so the security never asks for more than the exercise does.
    /// Gates behind the player switch off. Touching one sets off a short alarm, and nothing else is lost.
    /// Getting past a gate makes no sound: only the alarm does.
    /// </summary>
    public class SecurityGates : MonoBehaviour
    {
        [SerializeField] private HeadHeight head;
        [SerializeField] private RepetitionTracker tracker;
        [SerializeField] private ScreenFade fade;
        [Tooltip("Plays its clip when the player touches a gate.")]
        [FormerlySerializedAs("siren")]
        [SerializeField] private AudioSource alarmSound;

        [Header("Height of the gates")]
        [Tooltip("Share of the movement (from standing to touching the chair) the player goes down to pass under.")]
        [SerializeField, Range(0.3f, 0.9f)] private float passDepth = 0.55f;
        [Tooltip("From the eyes to the top of the head (m).")]
        [SerializeField] private float headTop = 0.12f;
        [Tooltip("Space between the head and the gate when the player passes at that depth (m).")]
        [SerializeField] private float clearance = 0.05f;

        [Header("Touching a gate")]
        [Tooltip("The gate touches the head between these distances from the eyes, along the corridor (m).")]
        [SerializeField] private float headFront = 0.05f;
        [SerializeField] private float headBack = 0.17f;
        [Tooltip("A gate switches off when it is this far behind the eyes (m).")]
        [SerializeField] private float offBehind = 0.25f;
        [Tooltip("It switches on again when it is this far in front of the eyes (m).")]
        [SerializeField] private float onAhead = 0.15f;

        [Header("Alarm")]
        [SerializeField] private float alarmSeconds = 1.3f;
        [SerializeField] private Color flashColor = new Color(1f, 0.08f, 0.15f, 0.22f);
        [SerializeField] private int flashes = 3;

        private SecurityGate[] gates;
        private SecurityGate ringing;

        /// <summary>Eye height under which the player passes the gates.</summary>
        public float PassHeight { get; private set; }

        public float AlarmSeconds => alarmSeconds;

        // After Awake, so the copies of the tiles made by the corridor are included.
        private void Start()
        {
            Collect();
            UpdateHeights();
        }

        private void Collect()
        {
            if (gates == null) gates = GetComponentsInChildren<SecurityGate>(true);
        }

        /// <summary>The gate of the posts nearest to a place along the corridor (world z).</summary>
        public SecurityGate Nearest(float worldZ)
        {
            Collect();
            SecurityGate best = null;
            float bestDistance = float.MaxValue;
            foreach (var gate in gates)
            {
                if (!gate.isActiveAndEnabled) continue;
                float distance = Mathf.Abs(gate.PostZ - worldZ);
                if (distance < bestDistance) { best = gate; bestDistance = distance; }
            }
            return best;
        }

        /// <summary>True if the head of the player is in this gate.</summary>
        public bool Touches(SecurityGate gate)
        {
            if (gate == null) return false;
            float eye = head.EyePosition.z;
            float front = eye + headFront, back = eye - headBack;
            float z = gate.BeamZ;
            float apart = z > front ? z - front : z < back ? back - z : 0f;
            float reach = gate.Reach;
            if (apart > reach) return false;
            // A round cone is higher towards its sides.
            float raise = reach - Mathf.Sqrt(reach * reach - apart * apart);
            return head.Current > PassHeight + clearance + raise;
        }

        /// <summary>Red flashes and the alarm sound. The gate keeps flashing until <see cref="StopAlarm"/>.</summary>
        public void RaiseAlarm(SecurityGate gate)
        {
            StopAlarm();
            ringing = gate;
            if (ringing != null) ringing.SetAlarm(true);
            if (fade != null) fade.Pulse(flashColor, flashes, alarmSeconds);
            if (alarmSound != null) alarmSound.Play();
        }

        public void StopAlarm()
        {
            if (ringing != null) ringing.SetAlarm(false);
            ringing = null;
            if (fade != null) fade.StopPulse();
        }

        private void Update()
        {
            Collect();
            UpdateHeights();
            float eye = head.EyePosition.z;
            float lowest = head.FloorHeight + PassHeight + headTop + clearance;
            foreach (var gate in gates)
            {
                if (!gate.isActiveAndEnabled) continue;
                gate.SetHeight(lowest);
                if (gate.Armed && gate.BeamZ + gate.Reach < eye - offBehind) gate.SetArmed(false);
                // Only once it is back in front, so a gate that swept over the player stays off.
                else if (!gate.Armed && gate.BeamZ - gate.Reach > eye + onAhead) gate.SetArmed(true);
            }
        }

        private void UpdateHeights()
        {
            float standing, touch;
            if (tracker != null && tracker.IsTracking)
            {
                standing = tracker.StandingHeight;
                touch = tracker.TouchHeight;
            }
            else
            {
                standing = PlayerCalibration.StandingHeight;
                touch = PlayerCalibration.IsCalibrated ? PlayerCalibration.TouchHeight
                    : standing * PlayerCalibration.DefaultSeatedRatio + PlayerCalibration.TouchMargin;
            }
            PassHeight = Mathf.Lerp(standing, touch, passDepth);
        }
    }
}
