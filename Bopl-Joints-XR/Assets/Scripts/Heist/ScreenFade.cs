using System;
using System.Collections;
using UnityEngine;

namespace BoplJoints.Heist
{
    /// <summary>
    /// Short fade to black in front of the eyes. Used when the player changes place at once, which is more
    /// comfortable than seeing the world jump.
    /// </summary>
    public class ScreenFade : MonoBehaviour
    {
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        [SerializeField] private MeshRenderer quad;
        [SerializeField] private float seconds = 0.25f;

        private MaterialPropertyBlock block;
        private Action pending;
        private float alpha;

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

        private IEnumerator Run()
        {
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

        private void Show(float value)
        {
            alpha = value;
            quad.enabled = alpha > 0f;
            block.SetColor(BaseColor, new Color(0f, 0f, 0f, alpha));
            quad.SetPropertyBlock(block);
        }
    }
}
