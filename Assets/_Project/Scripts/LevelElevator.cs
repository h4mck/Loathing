using UnityEngine;

namespace Loathing
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BoxCollider), typeof(Rigidbody))]
    public sealed class LevelElevator : MonoBehaviour
    {
        [SerializeField] private Transform cabin;
        [SerializeField] private Transform upperStop;
        [SerializeField] private Transform checkpoint;
        [SerializeField] private GameObject rearGate;
        [SerializeField, Min(0.1f)] private float travelSeconds = 4f;

        private FirstPersonController rider;
        private Vector3 lowerPosition;
        private float elapsed;
        private bool arrived;

        private void OnTriggerEnter(Collider other)
        {
            if (arrived || rider != null || !other.TryGetComponent(out FirstPersonController player))
                return;

            lowerPosition = cabin.position;
            rearGate.SetActive(true);
            rider = player;
            rider.BeginElevatorRide();
            rider.transform.SetPositionAndRotation(checkpoint.position, checkpoint.rotation);
        }

        private void Update()
        {
            if (rider == null)
                return;

            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / travelSeconds);
            float shake = Mathf.Sin(elapsed * 31f) * Mathf.Sin(t * Mathf.PI);
            cabin.position = Vector3.Lerp(lowerPosition, upperStop.position, Mathf.SmoothStep(0f, 1f, t))
                + Vector3.up * (shake * 0.035f);
            rider.transform.SetPositionAndRotation(checkpoint.position, checkpoint.rotation);
            rider.SetElevatorShake(shake * 1.2f);
            if (t < 1f)
                return;

            cabin.position = upperStop.position;
            arrived = true;
            rider.ArriveAtElevatorCheckpoint(checkpoint);
            rider = null;
        }
    }
}
