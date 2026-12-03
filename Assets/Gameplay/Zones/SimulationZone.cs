using UnityEngine;

namespace GreatVoyage.Zones
{
    [RequireComponent(typeof(Rigidbody))]
    public sealed class SimulationZone : MonoBehaviour
    {
        [SerializeField] private string zoneId;
        [SerializeField] private bool interior;
        public bool Interior => interior;
        public void SetInterior(bool value) { interior=value; }
        [SerializeField] private Vector3 localOrigin;
        [SerializeField] private Bounds membershipBounds;
        [SerializeField] private Renderer[] content;
        [SerializeField] private Renderer[] blackMasks;
        private bool[] originalForceOff;
        private Rigidbody body;
        private ZoneSimulationMarker[] markers;
        public string Id => zoneId;
        public Vector3 LocalOrigin => localOrigin;
        public bool IsVisible { get; private set; }
        private void Awake()
        {
            body=GetComponent<Rigidbody>();
            markers=GetComponentsInChildren<ZoneSimulationMarker>(true);
            if(content!=null && blackMasks!=null) SetVisible(false);
        }
        public void Configure(string id, Vector3 origin, Bounds bounds, Renderer[] renderers, Renderer[] masks)
        { zoneId=id; localOrigin=origin; membershipBounds=bounds; content=renderers; blackMasks=masks; }
        public void Follow(Transform carrier)
        {
            // Publish the authored Transform before the loader synchronizes physics.
            // Rigidbody pose setters can leave child Transform queries on the previous pose.
            transform.SetPositionAndRotation(carrier.TransformPoint(localOrigin), carrier.rotation);
            foreach(var marker in markers) if(marker && marker.isActiveAndEnabled) marker.ApplyPhysicsPose();
        }
        public bool ValidatePhysics(out string error)
        {
            if(content==null || blackMasks==null)
            { error=$"Zone {zoneId} has no authored rendering lists."; return false; }
            if(!body || !body.isKinematic || body.useGravity || body.interpolation!=RigidbodyInterpolation.None)
            { error=$"Zone {zoneId} requires a non-interpolated kinematic Rigidbody without gravity."; return false; }
            error=null;
            return true;
        }
        public sealed class VisibilitySnapshot
        {
            internal bool Visible;
            internal bool[] ContentOff, MaskEnabled;
        }
        public VisibilitySnapshot CaptureVisibility()
        {
            var state=new VisibilitySnapshot { Visible=IsVisible, ContentOff=new bool[content.Length], MaskEnabled=new bool[blackMasks.Length] };
            for(int i=0;i<content.Length;i++) if(content[i]) state.ContentOff[i]=content[i].forceRenderingOff;
            for(int i=0;i<blackMasks.Length;i++) if(blackMasks[i]) state.MaskEnabled[i]=blackMasks[i].enabled;
            return state;
        }
        public void RestoreVisibility(VisibilitySnapshot state)
        {
            IsVisible=state.Visible;
            for(int i=0;i<content.Length;i++) if(content[i]) content[i].forceRenderingOff=state.ContentOff[i];
            for(int i=0;i<blackMasks.Length;i++) if(blackMasks[i]) blackMasks[i].enabled=state.MaskEnabled[i];
        }
        public bool Contains(Vector3 worldPosition) => membershipBounds.Contains(transform.InverseTransformPoint(worldPosition));
        public void SetVisible(bool visible)
        {
            if (originalForceOff == null)
            {
                originalForceOff = new bool[content.Length];
                for(int i=0;i<content.Length;i++) if(content[i]) originalForceOff[i]=content[i].forceRenderingOff;
            }
            IsVisible=visible;
            for(int i=0;i<content.Length;i++)
                if(content[i]) content[i].forceRenderingOff = !visible || originalForceOff[i];
            foreach(var mask in blackMasks) if(mask) mask.enabled=!visible;
        }
        private void OnDestroy()
        {
            if(originalForceOff==null) return;
            for(int i=0;i<content.Length;i++) if(content[i]) content[i].forceRenderingOff=originalForceOff[i];
        }
    }
}

