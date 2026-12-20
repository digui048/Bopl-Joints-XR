using System;
using System.Collections;
using BoplJoints.Tracking;
using Oculus.Interaction;
using UnityEngine;

namespace BoplJoints.Heist
{
    /// <summary>
    /// The gem at the end of a mission. When the platform arrives, it lifts off its pedestal and floats to a point
    /// in easy reach in front of the player, so taking it never asks for a stretch or a bend. Grabbing it with a
    /// hand or a controller ends the mission, and the gem goes into the thief's bag.
    /// Taking the gem is game interaction, not part of the exercise.
    /// </summary>
    public class GemPickup : MonoBehaviour
    {
        [SerializeField] private Grabbable grabbable;
        [Tooltip("Hand and controller grab. Switched on only while the gem is offered.")]
        [SerializeField] private GameObject[] grabs;
        [SerializeField] private Renderer body;
        [SerializeField] private HeadHeight head;

        [Header("Where it is offered (m from the eyes)")]
        [SerializeField] private float ahead = 0.4f;
        [SerializeField] private float below = 0.15f;

        [Header("Movement")]
        [SerializeField] private float floatSeconds = 2.5f;
        [Tooltip("How high it rises above the straight path on its way to the player (m).")]
        [SerializeField] private float arc = 0.25f;
        [Tooltip("Turns per second around its vertical axis, in degrees.")]
        [SerializeField] private float spin = 60f;
        [SerializeField] private float bob = 0.015f;
        [Tooltip("Size while offered, compared with its size on the pedestal.")]
        [SerializeField] private float offeredScale = 1.15f;

        [Header("Taken (s)")]
        [Tooltip("Time in the hand before it goes into the bag.")]
        [SerializeField] private float holdSeconds = 1f;
        [SerializeField] private float vanishSeconds = 0.4f;

        private Transform home;
        private Vector3 restPosition;
        private Quaternion restRotation;
        private Vector3 restScale;
        private Action onTaken;
        private Coroutine routine;
        private bool offered;
        private bool taken;
        private bool paused;
        private bool initialised;

        /// <summary>True while the gem waits in front of the player to be taken.</summary>
        public bool IsWaiting => offered && !taken;

        private void Awake() => Init();

        // The gem room starts switched off, so the session may reset the gem before its Awake has run.
        private void Init()
        {
            if (initialised) return;
            initialised = true;
            home = transform.parent;
            restPosition = transform.localPosition;
            restRotation = transform.localRotation;
            restScale = transform.localScale;
            SetGrabs(false);
        }

        private void OnEnable() => grabbable.WhenPointerEventRaised += OnPointerEvent;
        private void OnDisable() => grabbable.WhenPointerEventRaised -= OnPointerEvent;

        /// <summary>Each mission has its own gem.</summary>
        public void SetLook(Material material)
        {
            if (material != null) body.sharedMaterial = material;
        }

        /// <summary>Floats to the player and calls back once it has been taken.</summary>
        public void Offer(Action whenTaken)
        {
            ResetGem();
            onTaken = whenTaken;
            routine = StartCoroutine(FloatToPlayer());
        }

        /// <summary>While paused it cannot be taken.</summary>
        public void SetPaused(bool value)
        {
            paused = value;
            SetGrabs(offered && !taken && !paused);
        }

        /// <summary>Back on its pedestal.</summary>
        public void ResetGem()
        {
            Init();
            if (routine != null) StopCoroutine(routine);
            routine = null;
            onTaken = null;
            offered = taken = paused = false;
            SetGrabs(false);
            if (transform.parent != home) transform.SetParent(home, false);
            transform.localPosition = restPosition;
            transform.localRotation = restRotation;
            transform.localScale = restScale;
            body.enabled = true;
        }

        private IEnumerator FloatToPlayer()
        {
            // In front of the eyes as they are now, seated or standing.
            Vector3 eyes = head.EyePosition;
            var to = new Vector3(eyes.x, head.FloorHeight + head.Current - below, eyes.z + ahead);
            Vector3 from = transform.position;
            Vector3 startScale = transform.localScale;
            for (float t = 0f; t < 1f; t += Time.deltaTime / floatSeconds)
            {
                float s = Mathf.SmoothStep(0f, 1f, t);
                transform.position = Vector3.Lerp(from, to, s) + Vector3.up * (Mathf.Sin(s * Mathf.PI) * arc);
                transform.localScale = startScale * Mathf.Lerp(1f, offeredScale, s);
                Spin();
                yield return null;
            }

            offered = true;
            SetGrabs(!paused);
            for (float t = 0f; !taken; t += Time.deltaTime)
            {
                transform.position = to + Vector3.up * (Mathf.Sin(t * 2f) * bob);
                Spin();
                yield return null;
            }
        }

        private void Spin() => transform.Rotate(Vector3.up, spin * Time.deltaTime, Space.World);

        private void OnPointerEvent(PointerEvent evt)
        {
            if (evt.Type != PointerEventType.Select || !offered || taken || paused) return;
            taken = true;
            if (routine != null) StopCoroutine(routine);
            routine = StartCoroutine(IntoTheBag());
        }

        private IEnumerator IntoTheBag()
        {
            yield return new WaitForSeconds(holdSeconds);
            // Letting go of the grab first, so the hand is free again.
            SetGrabs(false);
            Vector3 size = transform.localScale;
            for (float t = 0f; t < 1f; t += Time.deltaTime / vanishSeconds)
            {
                transform.localScale = size * (1f - Mathf.SmoothStep(0f, 1f, t));
                yield return null;
            }
            body.enabled = false;
            routine = null;
            var callback = onTaken;
            onTaken = null;
            callback?.Invoke();
        }

        private void SetGrabs(bool on)
        {
            foreach (var grab in grabs)
                if (grab != null && grab.activeSelf != on) grab.SetActive(on);
        }
    }
}
