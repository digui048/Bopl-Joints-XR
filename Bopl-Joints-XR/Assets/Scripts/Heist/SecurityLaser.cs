using UnityEngine;

namespace BoplJoints.Heist
{
    /// <summary>A laser beam between the two security posts of a corridor tile.</summary>
    public class SecurityLaser : SecurityGate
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

        public override float BeamZ => gate.position.z;

        public override float Slide
        {
            get => -gate.localPosition.z;
            set { var p = gate.localPosition; gate.localPosition = new Vector3(p.x, p.y, -value); }
        }

        public override void SetHeight(float worldY)
        {
            var p = gate.localPosition;
            float y = worldY - transform.position.y;
            if (!Mathf.Approximately(p.y, y)) gate.localPosition = new Vector3(p.x, y, p.z);
        }

        protected override void Refresh(bool on, bool flash)
        {
            beam.enabled = glow.enabled = on;
            beam.sharedMaterial = lenses.sharedMaterial = flash ? flashMaterial : on ? onMaterial : offMaterial;
            glow.sharedMaterial = flash ? glowFlashMaterial : glowMaterial;
        }
    }
}
