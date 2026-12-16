using UnityEngine;

namespace BoplJoints.Heist
{
    /// <summary>
    /// Something at the security posts of a corridor tile that the player must stay under: a laser or a camera.
    /// <see cref="SecurityGates"/> sets its height for each player and switches it off once the player has passed.
    /// </summary>
    public abstract class SecurityGate : MonoBehaviour
    {
        [Tooltip("Flashes per second during the alarm. Keep it at 3 or less.")]
        [SerializeField] private float flashRate = 2.5f;

        private bool armed = true;
        private bool alarm;
        private bool flashing;

        public bool Armed => armed;

        /// <summary>Where the posts are along the corridor (world z).</summary>
        public float PostZ => transform.position.z;

        /// <summary>Middle of the guarded zone along the corridor, where the player passes (world z).</summary>
        public abstract float BeamZ { get; }

        /// <summary>Half the length of the guarded zone along the corridor (m). 0 for a thin beam.</summary>
        public virtual float Reach => 0f;

        /// <summary>How far the guarded zone has moved from the posts towards the player (m).</summary>
        public abstract float Slide { get; set; }

        /// <summary>Puts the lowest guarded point, where the player passes, at a height in the world.</summary>
        public abstract void SetHeight(float worldY);

        public void SetArmed(bool value)
        {
            if (armed == value) return;
            armed = value;
            if (armed) Slide = 0f;
            Show();
        }

        public void SetAlarm(bool value)
        {
            alarm = value;
            flashing = false;
            Show();
        }

        protected virtual void OnEnable() => Show();

        private void Update()
        {
            if (!alarm) return;
            bool on = Mathf.Repeat(Time.time * flashRate, 1f) < 0.5f;
            if (on == flashing) return;
            flashing = on;
            Show();
        }

        private void Show() => Refresh(armed || alarm, flashing);

        /// <summary>Updates the look: on (guarding), off (passed) or flashing (alarm).</summary>
        protected abstract void Refresh(bool on, bool flash);
    }
}
