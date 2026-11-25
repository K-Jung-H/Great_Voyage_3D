using UnityEngine;

namespace GreatVoyage.Zones
{
    // Fixed ticks advance simulation; the Zone publishes world poses after the carrier moves.
    [RequireComponent(typeof(Rigidbody))]
    public sealed class ZoneSimulationMarker : MonoBehaviour
    {
        private Rigidbody body;
        private Vector3 origin;
        public int SimulationTicks { get; private set; }
        public float ElapsedSeconds { get; private set; }
        private void Awake() { body=GetComponent<Rigidbody>(); origin=transform.localPosition; }
        private void FixedUpdate()
        {
            SimulationTicks++;
            ElapsedSeconds+=Time.fixedDeltaTime;
        }
        public void ApplyPhysicsPose()
        {
            if(!body) return;
            body.position=transform.parent.TransformPoint(origin+Vector3.forward*Mathf.Sin(ElapsedSeconds)*1.5f);
            body.rotation=transform.parent.rotation;
        }
        [ContextMenu("Report Simulation State")]
        private void Report()
        {
            var zone=GetComponentInParent<SimulationZone>();
            Debug.Log($"Zone={zone.Id}, visible={zone.IsVisible}, ticks={SimulationTicks}, elapsed={ElapsedSeconds:F2}, collider={GetComponent<Collider>().enabled}",this);
        }
    }
}
