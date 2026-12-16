using TMPro;
using UnityEngine;

namespace BoplJoints.Heist
{
    /// <summary>
    /// Eye scanner that comes down from the ceiling in front of the player after each laser or camera. When the
    /// player stands up fully it reads their eye, opens the way and goes back up, without a sound. It never fails
    /// and never hurries: it waits until the player is standing.
    /// </summary>
    public class EyeScanner : MonoBehaviour
    {
        private enum State { Hidden, Lowering, Ready, Scanning, Granted, Raising }

        [Tooltip("Everything that is seen. Hidden while the scanner is in the ceiling.")]
        [SerializeField] private GameObject visual;
        [Tooltip("Body of the scanner, with the middle of its lens at its origin. The lens looks back along the corridor.")]
        [SerializeField] private Transform body;
        [Tooltip("Pole from the ceiling to the body, one metre long and centred (scaled).")]
        [SerializeField] private Transform pole;
        [SerializeField] private Transform scanLine;
        [SerializeField] private Renderer led;
        [SerializeField] private TMP_Text label;

        [Header("Look")]
        [SerializeField] private Material waitingMaterial;
        [SerializeField] private Material grantedMaterial;
        [SerializeField] private string waitingText = "EYE SCAN";
        [SerializeField] private string grantedText = "ACCESS GRANTED";
        [SerializeField] private Color waitingColor = new Color(0.96f, 0.91f, 0.78f);
        [SerializeField] private Color grantedColor = new Color(0.31f, 0.89f, 0.65f);

        [Header("Movement")]
        [Tooltip("Height of the corridor ceiling in the world (m).")]
        [SerializeField] private float ceiling = 3.2f;
        [Tooltip("From the middle of the lens to the top of the body (m).")]
        [SerializeField] private float bodyTop = 0.145f;
        [SerializeField] private float speed = 2f;
        [Tooltip("The way is clear once the lens has gone up this far (m).")]
        [SerializeField] private float clearAbove = 0.35f;

        [Header("Scan (s)")]
        [SerializeField] private float scanSeconds = 0.7f;
        [SerializeField] private float grantedSeconds = 0.35f;
        [Tooltip("How far the scan line moves up and down over the lens (m).")]
        [SerializeField] private float scanTravel = 0.04f;

        private State state = State.Hidden;
        private Transform home;
        private float height;
        private float target;
        private float timer;
        private bool scanQueued;

        /// <summary>True from the moment it starts coming down until it is back in the ceiling.</summary>
        public bool Busy => state != State.Hidden;

        /// <summary>True once the eye has been read, until the scanner comes down again.</summary>
        public bool Granted { get; private set; }

        /// <summary>True when nothing is in front of the player's face.</summary>
        public bool IsClear => state == State.Hidden || (state == State.Raising && height > target + clearAbove);

        private void Awake()
        {
            home = transform.parent;
            Hide();
        }

        /// <summary>
        /// Comes down so the middle of its lens stops at this point. It moves with <paramref name="follow"/>,
        /// the part of the museum it hangs from.
        /// </summary>
        public void Deploy(Vector3 lens, Transform follow)
        {
            transform.SetParent(follow != null ? follow : home, true);
            transform.SetPositionAndRotation(new Vector3(lens.x, ceiling, lens.z), Quaternion.identity);
            if (state == State.Hidden) height = ceiling + bodyTop;
            target = lens.y;
            scanQueued = false;
            Granted = false;
            if (led != null) led.sharedMaterial = waitingMaterial;
            if (label != null) { label.text = waitingText; label.color = waitingColor; }
            scanLine.gameObject.SetActive(false);
            visual.SetActive(true);
            Place();
            state = State.Lowering;
        }

        /// <summary>Reads the eye as soon as it is in place, then goes back up.</summary>
        public void Scan()
        {
            if (state == State.Lowering) scanQueued = true;
            else if (state == State.Ready) StartScan();
        }

        /// <summary>Goes back up without reading the eye.</summary>
        public void Retract()
        {
            if (state != State.Lowering && state != State.Ready && state != State.Scanning) return;
            scanQueued = false;
            scanLine.gameObject.SetActive(false);
            target = Mathf.Min(target, height);
            state = State.Raising;
        }

        /// <summary>Back in the ceiling at once.</summary>
        public void Hide()
        {
            state = State.Hidden;
            scanQueued = false;
            visual.SetActive(false);
            if (home != null && transform.parent != home) transform.SetParent(home, true);
        }

        private void Update()
        {
            switch (state)
            {
                case State.Lowering:
                    if (!MoveTo(target)) break;
                    state = State.Ready;
                    if (scanQueued) StartScan();
                    break;

                case State.Scanning:
                    timer += Time.deltaTime;
                    float wave = Mathf.Sin(timer / scanSeconds * 2f * Mathf.PI);
                    var p = scanLine.localPosition;
                    scanLine.localPosition = new Vector3(p.x, wave * scanTravel, p.z);
                    if (timer < scanSeconds) break;
                    scanLine.gameObject.SetActive(false);
                    if (led != null) led.sharedMaterial = grantedMaterial;
                    if (label != null) { label.text = grantedText; label.color = grantedColor; }
                    Granted = true;
                    timer = 0f;
                    state = State.Granted;
                    break;

                case State.Granted:
                    timer += Time.deltaTime;
                    if (timer >= grantedSeconds) state = State.Raising;
                    break;

                case State.Raising:
                    if (MoveTo(ceiling + bodyTop)) Hide();
                    break;
            }
        }

        private void StartScan()
        {
            scanQueued = false;
            timer = 0f;
            scanLine.gameObject.SetActive(true);
            state = State.Scanning;
        }

        // Moves the body and slows down at the end. True when there.
        private bool MoveTo(float y)
        {
            float step = speed * Time.deltaTime * Mathf.Clamp(Mathf.Abs(y - height) / 0.25f, 0.15f, 1f);
            height = Mathf.MoveTowards(height, y, step);
            Place();
            return Mathf.Approximately(height, y);
        }

        private void Place()
        {
            var b = body.localPosition;
            body.localPosition = new Vector3(b.x, height - ceiling, b.z);
            float length = Mathf.Max(0.001f, ceiling - (height + bodyTop));
            var p = pole.localPosition;
            pole.localPosition = new Vector3(p.x, -length / 2f, p.z);
            pole.localScale = new Vector3(1f, length, 1f);
        }
    }
}
