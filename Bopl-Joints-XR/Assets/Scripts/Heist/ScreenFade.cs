using System;
using System.Collections;
using UnityEngine;

namespace BoplJoints.Heist
{
    /// <summary>
    /// Short fade to black in front of the eyes. Used when the player changes place at once, which is more
    /// comfortable than seeing the world jump. It can also tint the view for a moment, for the alarm.
    /// </summary>
    public class ScreenFade : MonoBehaviour
    {
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        [SerializeField] private MeshRenderer quad;
        [SerializeField] private float seconds = 0.25f;

        private MaterialPropertyBlock block;
        private Action pending;
        private float alpha;
        private bool pulsing;

        private void Awake()
        {
            block = new MaterialPropertyBlock();
            Show(0f);
        }

        private void OnDisable() => RunPending();

        /// <summary>Fades out, runs the change in the dark and fades in again.</summary>
        public void Cut(Action change)
        {
            StopAllCoroutines();
            RunPending();
            pending = change;
            StartCoroutine(Run());
        }

        /// <summary>Tints the view with a colour that pulses a few times. The alpha of the colour is the strongest tint.</summary>
        public void Pulse(Color color, int pulses, float duration)
        {
            if (pending != null) return;
            StopAllCoroutines();
            StartCoroutine(RunPulse(color, Mathf.Max(1, pulses), Mathf.Max(0.1f, duration)));
        }

        /// <summary>Ends a pulse at once. A fade to black goes on.</summary>
        public void StopPulse()
        {
            if (pending != null || !pulsing) return;
            StopAllCoroutines();
            pulsing = false;
            Show(0f);
        }

        private IEnumerator RunPulse(Color color, int pulses, float duration)
        {
            pulsing = true;
            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                float wave = Mathf.Sin(t / duration * pulses * Mathf.PI);
                Show(color.a * wave * wave, color);
                yield return null;
            }
            pulsing = false;
            Show(0f);
        }

        private IEnumerator Run()
        {
            pulsing = false;
            while (alpha < 1f) { Show(Mathf.MoveTowards(alpha, 1f, Time.deltaTime / seconds)); yield return null; }
            RunPending();
            yield return null;
            while (alpha > 0f) { Show(Mathf.MoveTowards(alpha, 0f, Time.deltaTime / seconds)); yield return null; }
        }

        private void RunPending()
        {
            var change = pending;
            pending = null;
            change?.Invoke();
        }

        private void Show(float value) => Show(value, Color.black);

        private void Show(float value, Color color)
        {
            alpha = value;
            quad.enabled = alpha > 0f;
            block.SetColor(BaseColor, new Color(color.r, color.g, color.b, alpha));
            quad.SetPropertyBlock(block);
        }
    }
}
