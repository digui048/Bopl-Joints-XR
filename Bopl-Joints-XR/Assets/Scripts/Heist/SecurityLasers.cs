using BoplJoints.Tracking;
using UnityEngine;

namespace BoplJoints.Heist
{
    /// <summary>
    /// The laser gates of the museum. Each player gets the beams at their own height: they pass under them by going
    /// down a bit more than half of the movement, so the lasers never ask for more than the exercise does.
    /// Gates behind the player switch off. Touching a beam sets off a short alarm, and nothing else is lost.
    /// </summary>
    public class SecurityLasers : MonoBehaviour
    {
        [SerializeField] private HeadHeight head;
        [SerializeField] private RepetitionTracker tracker;
        [SerializeField] private ScreenFade fade;
        [SerializeField] private AudioSource siren;

        [Header("Height of the beams")]
        [Tooltip("Share of the movement (from standing to touching the chair) the player goes down to pass under.")]
        [SerializeField, Range(0.3f, 0.9f)] private float passDepth = 0.55f;
        [Tooltip("From the eyes to the top of the head (m).")]
        [SerializeField] private float headTop = 0.12f;
        [Tooltip("Space between the head and the beam when the player passes at that depth (m).")]
        [SerializeField] private float clearance = 0.05f;

        [Header("Touching a beam")]
        [Tooltip("The beam touches the head between these distances from the eyes, along the corridor (m).")]
        [SerializeField] private float headFront = 0.05f;
        [SerializeField] private float headBack = 0.17f;
        [Tooltip("A gate switches off when its beam is this far behind the eyes (m).")]
        [SerializeField] private float offBehind = 0.25f;
        [Tooltip("It switches on again when its posts are this far in front of the eyes (m).")]
        [SerializeField] private float onAhead = 0.15f;

        [Header("Alarm")]
        [SerializeField] private float alarmSeconds = 1.3f;
        [SerializeField] private Color flashColor = new Color(1f, 0.08f, 0.15f, 0.22f);
        [SerializeField] private int flashes = 3;

        private SecurityLaser[] lasers;
        private SecurityLaser ringing;

        /// <summary>Eye height under which the player passes the beams.</summary>
        public float PassHeight { get; private set; }

        public float AlarmSeconds => alarmSeconds;

        private void Awake()
        {
            if (siren != null && siren.clip == null) siren.clip = SirenClip();
        }

        // After Awake, so the copies of the tiles made by the corridor are included.
        private void Start()
        {
            lasers = GetComponentsInChildren<SecurityLaser>(true);
            UpdateHeights();
        }

        /// <summary>The gate of the posts nearest to a place along the corridor (world z).</summary>
        public SecurityLaser Nearest(float worldZ)
        {
            SecurityLaser best = null;
            float bestDistance = float.MaxValue;
            foreach (var laser in lasers)
            {
                if (!laser.isActiveAndEnabled) continue;
                float distance = Mathf.Abs(laser.PostZ - worldZ);
                if (distance < bestDistance) { best = laser; bestDistance = distance; }
            }
            return best;
        }

        /// <summary>True if the head of the player is in the beam of this gate.</summary>
        public bool Touches(SecurityLaser laser)
        {
            if (laser == null) return false;
            float along = laser.BeamZ - head.EyePosition.z;
            if (along > headFront || along < -headBack) return false;
            return head.Current > PassHeight + clearance;
        }

        /// <summary>Red flashes and a short siren. The gate keeps flashing until <see cref="StopAlarm"/>.</summary>
        public void RaiseAlarm(SecurityLaser laser)
        {
            StopAlarm();
            ringing = laser;
            if (ringing != null) ringing.SetAlarm(true);
            if (fade != null) fade.Pulse(flashColor, flashes, alarmSeconds);
            if (siren != null) siren.Play();
        }

        public void StopAlarm()
        {
            if (ringing != null) ringing.SetAlarm(false);
            ringing = null;
            if (fade != null) fade.StopPulse();
        }

        private void Update()
        {
            UpdateHeights();
            float eye = head.EyePosition.z;
            float beamY = head.FloorHeight + PassHeight + headTop + clearance;
            foreach (var laser in lasers)
            {
                if (!laser.isActiveAndEnabled) continue;
                laser.SetHeight(beamY);
                if (laser.Armed && laser.BeamZ < eye - offBehind) laser.SetArmed(false);
                else if (!laser.Armed && laser.PostZ > eye + onAhead) laser.SetArmed(true);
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

        // Two-tone beeps, made here so the project needs no sound file.
        private static AudioClip SirenClip()
        {
            const int rate = 44100;
            const float beep = 0.16f, gap = 0.07f;
            int beeps = 4;
            int length = Mathf.CeilToInt(beeps * (beep + gap) * rate);
            var data = new float[length];
            for (int i = 0; i < length; i++)
            {
                float t = i / (float)rate;
                int index = Mathf.FloorToInt(t / (beep + gap));
                float local = t - index * (beep + gap);
                if (local > beep) continue;
                float frequency = index % 2 == 0 ? 988f : 740f;
                float envelope = Mathf.Clamp01(local / 0.01f) * Mathf.Clamp01((beep - local) / 0.03f);
                float wave = Mathf.Sin(2f * Mathf.PI * frequency * t) + 0.3f * Mathf.Sin(6f * Mathf.PI * frequency * t);
                data[i] = 0.35f * envelope * wave;
            }
            var clip = AudioClip.Create("Siren", length, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
