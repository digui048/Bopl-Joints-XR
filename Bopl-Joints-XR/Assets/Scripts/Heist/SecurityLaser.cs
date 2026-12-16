using UnityEngine;

namespace BoplJoints.Heist
{
    /// <summary>
    /// One laser gate on the security posts of a corridor tile. <see cref="SecurityLasers"/> sets its height for
    /// each player and switches it off once the player has passed it.
    /// </summary>
    public class SecurityLaser : MonoBehaviour
    {
        [Tooltip("Emitters and beam. Moved to the height of the beam, and along the corridor when it sweeps.")]
        [SerializeField] private Transform gate;
        [SerializeField] private Renderer beam;
        [SerializeField] private Renderer glow;
        [SerializeField] private Renderer lenses;

        [Header("Materials")]
        [SerializeField] private Material onMaterial;
        [SerializeField] private Material offMaterial;
        [SerializeField] private Material flashMaterial;
        [SerializeField] private Material glowMaterial;
        [SerializeField] private Material glowFlashMaterial;

        [Tooltip("Flashes per second during the alarm. Keep it at 3 or less.")]
        [SerializeField] private float flashRate = 2.5f;

        private bool armed = true;
        private bool alarm;
        private bool flashing;

        public bool Armed => armed;

        /// <summary>Where the beam is along the corridor (world z).</summary>
        public float BeamZ => gate.position.z;

        /// <summary>Where the posts are along the corridor (world z).</summary>
        public float PostZ => transform.position.z;

        /// <summary>How far the beam has moved from the posts, towards the player (m).</summary>
        public float Slide
        {
            get => -gate.localPosition.z;
            set { var p = gate.localPosition; gate.localPosition = new Vector3(p.x, p.y, -value); }
        }

        /// <summary>Puts the beam at a height in the world.</summary>
        public void SetHeight(float worldY)
        {
            var p = gate.localPosition;
            float y = worldY - transform.position.y;
            if (!Mathf.Approximately(p.y, y)) gate.localPosition = new Vector3(p.x, y, p.z);
        }

        public void SetArmed(bool value)
        {
            if (armed == value) return;
            armed = value;
            if (armed) Slide = 0f;
            Refresh();
        }

        public void SetAlarm(bool value)
        {
            alarm = value;
            flashing = false;
            Refresh();
        }

        private void OnEnable() => Refresh();

        private void Update()
        {
            if (!alarm) return;
            bool on = Mathf.Repeat(Time.time * flashRate, 1f) < 0.5f;
            if (on == flashing) return;
            flashing = on;
            Refresh();
        }

        private void Refresh()
        {
            beam.enabled = glow.enabled = armed || alarm;
            beam.sharedMaterial = lenses.sharedMaterial = flashing ? flashMaterial : armed || alarm ? onMaterial : offMaterial;
            glow.sharedMaterial = flashing ? glowFlashMaterial : glowMaterial;
        }
    }
}
