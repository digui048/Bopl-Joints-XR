using UnityEngine;

namespace BoplJoints.Heist
{
    /// <summary>
    /// A security camera hanging from the ceiling at the security posts. Its cone of light crosses the corridor
    /// with its lower edge at the height where the player passes. To sweep over the player it turns.
    /// </summary>
    public class SecurityCamera : SecurityGate
    {
        [Tooltip("Turns to aim. Its forward axis is the view of the camera.")]
        [SerializeField] private Transform head;
        [Tooltip("Cone of light, child of the head, with its tip on the lens. One metre long (scaled to its length).")]
        [SerializeField] private Renderer cone;
        [SerializeField] private Renderer led;

        [Header("View")]
        [Tooltip("Must match the cone mesh.")]
        [SerializeField, Range(3f, 25f)] private float halfAngle = 9f;
        [Tooltip("Length of the cone compared with the distance to the middle of the corridor.")]
        [SerializeField] private float coneLength = 1.9f;

        [Header("Materials")]
        [SerializeField] private Material coneMaterial;
        [SerializeField] private Material coneAlarmMaterial;
        [SerializeField] private Material ledOnMaterial;
        [SerializeField] private Material ledOffMaterial;
        [SerializeField] private Material ledFlashMaterial;

        private float bottom = 1.6f;
        private float slide;
        private float reach = 0.3f;

        public override float BeamZ => PostZ - slide;
        public override float Reach => reach;

        public override float Slide
        {
            get => slide;
            set { slide = value; Aim(); }
        }

        public override void SetHeight(float worldY)
        {
            if (Mathf.Abs(bottom - worldY) < 0.0005f) return;
            bottom = worldY;
            Aim();
        }

        protected override void OnEnable()
        {
            Aim();
            base.OnEnable();
        }

        // Aims at the middle of the corridor, so the lower edge of the cone is at the given height there.
        private void Aim()
        {
            if (head == null || cone == null) return;
            float tan = Mathf.Tan(halfAngle * Mathf.Deg2Rad);
            var target = new Vector3(transform.position.x, bottom, BeamZ);
            for (int i = 0; i < 4; i++)
            {
                Vector3 from = cone.transform.position;
                Vector3 view = target - from;
                float distance = view.magnitude;
                reach = distance * tan;
                // Seen across a sloping cone, its edge is further from the middle.
                float level = new Vector2(view.x, view.z).magnitude / distance;
                target.y = bottom + reach / Mathf.Max(0.3f, level);
                head.rotation = Quaternion.LookRotation(target - from, Vector3.up);
            }
            cone.transform.localScale = Vector3.one * (Vector3.Distance(cone.transform.position, target) * coneLength);
        }

        protected override void Refresh(bool on, bool flash)
        {
            cone.enabled = on;
            cone.sharedMaterial = flash ? coneAlarmMaterial : coneMaterial;
            led.sharedMaterial = flash ? ledFlashMaterial : on ? ledOnMaterial : ledOffMaterial;
        }
    }
}
