using System.Collections.Generic;
using UnityEngine;

namespace BoplJoints.Heist
{
    /// <summary>
    /// The museum moves towards the player instead of the player moving through it, so the platform, the menu
    /// and the real chair always stay aligned. The route is: safe room, one corridor tile per repetition,
    /// safe room... and the gem room at the end. What is left behind moves away until the dark fog hides it, and
    /// only then is it reused ahead. In each stretch the tiles take turns: laser, camera, laser...
    /// </summary>
    public class MuseumCorridor : MonoBehaviour
    {
        [Header("Modules (copied if the route needs more at the same time)")]
        [Tooltip("The first one is only used at the start: the light of its entrance was baked with the door closed.")]
        [SerializeField] private Transform[] safeRooms;
        [SerializeField] private Transform[] tiles;
        [SerializeField] private Transform gemRoom;
        [Tooltip("Door behind the player in the first room. It stays there.")]
        [SerializeField] private Transform shutter;

        [Header("Lengths (m)")]
        [SerializeField] private float safeRoomLength = 6f;
        [SerializeField] private float tileLength = 5f;
        [SerializeField] private float gemRoomLength = 7f;

        [Header("Where the platform stops inside each module (m from its entrance)")]
        [SerializeField] private float safeRoomStop = 2.5f;
        [SerializeField] private float gemRoomStop = 1.5f;
        [Tooltip("Security posts of a tile: lasers and cameras go here.")]
        [SerializeField] private float postOffset = 1.5f;

        [Tooltip("What is shown in front of and behind the player (m). Keep it longer than the fog.")]
        [SerializeField] private float viewDistance = 44f;

        // The shortest set of the menu: it decides how many safe rooms can be in view at once.
        private const int FewestRepetitions = 5;

        private struct Segment
        {
            public int Module;
            public float Start;
            public float Length;
            public bool Camera;
        }

        private readonly List<Segment> route = new List<Segment>();
        private readonly List<float> roomStarts = new List<float>();
        private readonly List<float> setStarts = new List<float>();
        private Transform[] modules;
        private SecurityLaser[] moduleLasers;
        private SecurityCamera[] moduleCameras;
        private int[] shownSegment;
        private float gemRoomStart;

        private float target;
        private float maxSpeed;
        private float acceleration = 0.5f;
        private float velocity;

        /// <summary>Place of the player along the route, in metres from the start of the first room.</summary>
        public float Position { get; private set; }
        public bool IsMoving { get; private set; }
        public float StartPosition => safeRoomStop;

        private void Awake()
        {
            float view = 2f * viewDistance;
            tiles = WithCopies(tiles, 0, Mathf.CeilToInt(view / tileLength) + 1);
            safeRooms = WithCopies(safeRooms, 1, Mathf.CeilToInt(view / (safeRoomLength + FewestRepetitions * tileLength)) + 1);
            modules = new Transform[safeRooms.Length + tiles.Length + 1];
            safeRooms.CopyTo(modules, 0);
            tiles.CopyTo(modules, safeRooms.Length);
            modules[modules.Length - 1] = gemRoom;
            moduleLasers = new SecurityLaser[modules.Length];
            moduleCameras = new SecurityCamera[modules.Length];
            for (int i = 0; i < modules.Length; i++)
            {
                moduleLasers[i] = modules[i].GetComponentInChildren<SecurityLaser>(true);
                moduleCameras[i] = modules[i].GetComponentInChildren<SecurityCamera>(true);
            }
            shownSegment = new int[modules.Length];
            Build(tiles.Length, 1);
        }

        /// <summary>Lays out a new route and puts the player back at the start.</summary>
        public void Build(int repetitions, int sets)
        {
            route.Clear();
            roomStarts.Clear();
            setStarts.Clear();
            float z = 0f;
            int tile = 0;
            for (int set = 0; set < sets; set++)
            {
                roomStarts.Add(z);
                Add(set == 0 ? 0 : 1 + (set - 1) % (safeRooms.Length - 1), safeRoomLength, ref z);
                setStarts.Add(z);
                for (int i = 0; i < repetitions; i++)
                    Add(safeRooms.Length + tile++ % tiles.Length, tileLength, ref z, i % 2 == 1);
            }
            gemRoomStart = z;
            Add(modules.Length - 1, gemRoomLength, ref z);
            JumpTo(StartPosition);
        }

        /// <summary>Position of the security posts of a repetition (set and repetition start at 0).</summary>
        public float PostPosition(int set, int repetition) => setStarts[set] + repetition * tileLength + postOffset;

        /// <summary>Stop in the safe room before the given set (0 is the start room).</summary>
        public float RoomPosition(int set) => roomStarts[set] + safeRoomStop;

        public float GemRoomPosition => gemRoomStart + gemRoomStop;

        /// <summary>Moves smoothly to a position, forwards or backwards, and brakes to stop on it.</summary>
        public void MoveTo(float position, float speed, float accelerate)
        {
            target = position;
            maxSpeed = speed;
            acceleration = Mathf.Max(0.05f, accelerate);
            IsMoving = true;
        }

        /// <summary>Brakes gently and stops as soon as possible.</summary>
        public void Halt()
        {
            if (!IsMoving) return;
            target = Position + Mathf.Sign(velocity) * velocity * velocity / (2f * acceleration);
        }

        /// <summary>Changes place at once. Use it behind a fade.</summary>
        public void JumpTo(float position)
        {
            Position = target = position;
            velocity = 0f;
            IsMoving = false;
            Place();
        }

        private void Update()
        {
            if (!IsMoving) return;
            float left = target - Position;
            // Highest speed that still allows braking in the distance left.
            float wanted = Mathf.Sign(left) * Mathf.Min(maxSpeed, Mathf.Sqrt(2f * acceleration * Mathf.Abs(left)));
            velocity = Mathf.MoveTowards(velocity, wanted, acceleration * 1.5f * Time.deltaTime);
            Position += velocity * Time.deltaTime;

            bool passed = Mathf.Sign(target - Position) != Mathf.Sign(left);
            if (Mathf.Abs(target - Position) < 0.003f || (passed && Mathf.Abs(velocity) < 0.2f))
            {
                Position = target;
                velocity = 0f;
                IsMoving = false;
            }
            Place();
        }

        // Copies look the same as the originals because they share their baked light.
        private static Transform[] WithCopies(Transform[] originals, int firstToCopy, int count)
        {
            if (originals.Length >= count) return originals;
            var all = new Transform[count];
            for (int i = 0; i < count; i++)
            {
                if (i < originals.Length) { all[i] = originals[i]; continue; }
                var original = originals[firstToCopy + (i - originals.Length) % (originals.Length - firstToCopy)];
                all[i] = Instantiate(original, original.parent);
                var from = original.GetComponentsInChildren<Renderer>(true);
                var to = all[i].GetComponentsInChildren<Renderer>(true);
                for (int r = 0; r < from.Length; r++)
                {
                    to[r].lightmapIndex = from[r].lightmapIndex;
                    to[r].lightmapScaleOffset = from[r].lightmapScaleOffset;
                }
            }
            return all;
        }

        private void Add(int module, float length, ref float z, bool camera = false)
        {
            route.Add(new Segment { Module = module, Start = z, Length = length, Camera = camera });
            z += length;
        }

        private void Place()
        {
            for (int i = 0; i < shownSegment.Length; i++) shownSegment[i] = -1;
            for (int i = 0; i < route.Count; i++)
            {
                var s = route[i];
                if (s.Start + s.Length < Position - viewDistance || s.Start > Position + viewDistance) continue;
                if (shownSegment[s.Module] < 0) shownSegment[s.Module] = i;
            }
            for (int i = 0; i < modules.Length; i++)
            {
                bool show = shownSegment[i] >= 0;
                if (modules[i].gameObject.activeSelf != show) modules[i].gameObject.SetActive(show);
                if (!show) continue;
                SetZ(modules[i], route[shownSegment[i]].Start);
                bool camera = route[shownSegment[i]].Camera;
                SetActive(moduleCameras[i], camera);
                SetActive(moduleLasers[i], !camera);
            }
            if (shutter == null) return;
            shutter.gameObject.SetActive(Position < viewDistance);
            SetZ(shutter, 0f);
        }

        private static void SetActive(Component part, bool active)
        {
            if (part != null && part.gameObject.activeSelf != active) part.gameObject.SetActive(active);
        }

        private void SetZ(Transform module, float routePosition)
        {
            var p = module.localPosition;
            module.localPosition = new Vector3(p.x, p.y, routePosition - Position);
        }
    }
}
