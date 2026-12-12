using UnityEngine;

namespace BoplJoints.Heist
{
    /// <summary>
    /// Matches the chair of the platform with the player's real chair. When the player is sitting during the
    /// calibration, the camera rig is moved so that the real chair falls exactly on the virtual one.
    /// The virtual chair stays hidden until then, so nobody sits on a chair that is not there.
    /// </summary>
    public class PlatformChair : MonoBehaviour
    {
        [SerializeField] private Transform rig;
        [SerializeField] private Transform centerEye;
        [SerializeField] private ScreenFade fade;

        [Header("Chair model")]
        [SerializeField] private GameObject model;
        [Tooltip("Seat and backrest: moved to the height of the real seat.")]
        [SerializeField] private Transform seat;
        [Tooltip("Legs, 1 m tall in the model: scaled to the height of the real seat.")]
        [SerializeField] private Transform legs;

        [Header("Body estimates (m)")]
        [Tooltip("Distance from the eyes back to the centre of the seat when sitting upright.")]
        [SerializeField] private float eyesToSeatCentre = 0.1f;
        [Tooltip("Height of the eyes above the seat when sitting upright.")]
        [SerializeField] private float eyesAboveSeat = 0.76f;
        [SerializeField] private float minimumSeatHeight = 0.36f;
        [SerializeField] private float maximumSeatHeight = 0.56f;

        /// <summary>Eyes of the player, to measure the pose while calibrating.</summary>
        public Transform Eyes => centerEye;

        /// <summary>True when the virtual chair matches the real one in this session.</summary>
        public bool IsPlaced { get; private set; }

        private void Awake() => model.SetActive(false);

        private void Start()
        {
            if (OVRManager.display != null) OVRManager.display.RecenteredPose += Forget;
        }

        private void OnDestroy()
        {
            if (OVRManager.display != null) OVRManager.display.RecenteredPose -= Forget;
        }

        /// <summary>Hides the chair until the next calibration. Recentring the headset breaks the match.</summary>
        public void Forget()
        {
            IsPlaced = false;
            model.SetActive(false);
        }

        /// <summary>Turns the player to look along the corridor, standing in front of the chair.</summary>
        public void AlignStanding(Vector3 eyes, Vector3 forward) =>
            fade.Cut(() => Align(eyes, forward, transform.position));

        /// <summary>Places the real chair on the virtual one, from the pose of the player sitting on it.</summary>
        public void AlignSeated(Vector3 eyes, Vector3 forward, float seatedHeadHeight) =>
            fade.Cut(() => PlaceChair(eyes, forward, seatedHeadHeight));

        private void PlaceChair(Vector3 eyes, Vector3 forward, float seatedHeadHeight)
        {
            Align(eyes, forward, model.transform.position + transform.forward * eyesToSeatCentre);

            float height = Mathf.Clamp(seatedHeadHeight - eyesAboveSeat, minimumSeatHeight, maximumSeatHeight);
            seat.localPosition = new Vector3(seat.localPosition.x, height, seat.localPosition.z);
            legs.localScale = new Vector3(1f, height, 1f);
            model.SetActive(true);
            IsPlaced = true;
        }

        // Rotates and moves the rig so that the measured eyes fall on 'place' looking along the corridor.
        private void Align(Vector3 eyes, Vector3 forward, Vector3 place)
        {
            forward.y = 0f;
            if (forward.sqrMagnitude > 0.01f)
            {
                float angle = Vector3.SignedAngle(forward, transform.forward, Vector3.up);
                rig.RotateAround(eyes, Vector3.up, angle);
            }
            rig.position += new Vector3(place.x - eyes.x, 0f, place.z - eyes.z);
        }
    }
}
