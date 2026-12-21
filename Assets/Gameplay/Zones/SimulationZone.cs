using System.Collections.Generic;
using GreatVoyage.Movement;
using UnityEngine;

namespace GreatVoyage.Zones
{
    [System.Flags]
    public enum SpaceChange
    {
        None = 0,
        NavigationGeometry = 1,
        Visual = 2
    }

    [RequireComponent(typeof(Rigidbody))]
    public sealed class SimulationZone : MonoBehaviour
    {
        [SerializeField] private string zoneId;
        [SerializeField] private bool interior;
        public bool Interior => interior;
        public void SetInterior(bool value) { interior = value; }
        [SerializeField] private Vector3 localOrigin;
        [SerializeField] private Bounds membershipBounds;
        [SerializeField] private Renderer[] content;
        [SerializeField] private Renderer[] blackMasks;
        private bool[] originalForceOff;
        private bool[] delegatedVisibility;
        private Rigidbody body;
        internal readonly List<PlanarActor> Actors = new();
        internal readonly List<Items.FieldItem> FieldItems = new();

        public string Id => zoneId;
        public Vector3 LocalOrigin => localOrigin;
        public Bounds LocalBounds => membershipBounds;
        public bool ShipSimulationActive { get; internal set; } = true;
        public bool IsVisible { get; private set; }
        public event System.Action<bool> VisibilityChanged;
        public event System.Action<SpaceChange> Changed;

        private void LateUpdate()
        {
            if (!ShipSimulationActive || Time.deltaTime <= 0)
                return;
            if (Actors.Count > 1)
            {
                ActorContacts.Separate(this);
            }
            float deltaTime = GameTime.DeltaFor(PauseTarget.Furniture);
            if (deltaTime <= 0)
                return;
            foreach (var actor in Actors)
            {
                if (!actor.IsPlayer && GameTime.IsPaused(PauseTarget.Crew))
                    continue;
                actor.Assignment?.TickWork(actor, deltaTime);
            }
        }

        public void NotifyChanged(SpaceChange changes)
        {
            if (changes == SpaceChange.None || Changed == null)
                return;

            foreach (System.Action<SpaceChange> handler in Changed.GetInvocationList())
            {
                try
                {
                    handler(changes);
                }
                catch (System.Exception exception)
                {
                    Debug.LogException(exception, this);
                }
            }
        }


        internal bool TryTakeContentVisibility(Renderer renderer, out bool forceOff)
        {
            forceOff = false;
            if (content == null) return false;
            CaptureOriginalVisibility();
            for (int i = 0; i < content.Length; i++)
                if (content[i] == renderer)
                {
                    forceOff = originalForceOff[i];
                    delegatedVisibility[i] = true;
                    return true;
                }
            return false;
        }
        internal void ReturnContentVisibility(Renderer renderer)
        {
            if (delegatedVisibility == null) return;
            for (int i = 0; i < content.Length; i++)
                if (ReferenceEquals(content[i], renderer)) delegatedVisibility[i] = false;
        }
        private bool OwnsContentVisibility(int index) => content[index] && !delegatedVisibility[index] &&
            content[index].GetComponentInParent<SimulationZone>() == this;
        private void CaptureOriginalVisibility()
        {
            if (originalForceOff != null) return;
            originalForceOff = new bool[content.Length];
            delegatedVisibility = new bool[content.Length];
            for (int i = 0; i < content.Length; i++)
                if (content[i]) originalForceOff[i] = content[i].forceRenderingOff;
        }
        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            if (content != null && blackMasks != null) SetVisible(false);
        }
        public void Configure(string id, Vector3 origin, Bounds bounds, Renderer[] renderers, Renderer[] masks)
        { zoneId = id; localOrigin = origin; membershipBounds = bounds; content = renderers; blackMasks = masks; }
        public void Follow(Transform carrier)
        {
            // Publish the authored Transform before the loader synchronizes physics.
            // Rigidbody pose setters can leave child Transform queries on the previous pose.
            transform.SetPositionAndRotation(carrier.TransformPoint(localOrigin), carrier.rotation);
        }
        public bool ValidatePhysics(out string error)
        {
            if (content == null || blackMasks == null)
            { error = $"Zone {zoneId} has no authored rendering lists."; return false; }
            if (!body || !body.isKinematic || body.useGravity || body.interpolation != RigidbodyInterpolation.None)
            { error = $"Zone {zoneId} requires a non-interpolated kinematic Rigidbody without gravity."; return false; }
            error = null;
            return true;
        }

        public bool Contains(Vector3 worldPosition) => membershipBounds.Contains(transform.InverseTransformPoint(worldPosition));
        public void SetVisible(bool visible)
        {
            bool changed = IsVisible != visible;
            CaptureOriginalVisibility();
            IsVisible = visible;
            for (int i = 0; i < content.Length; i++)
                if (OwnsContentVisibility(i)) content[i].forceRenderingOff = !visible || originalForceOff[i];
            foreach (var mask in blackMasks) if (mask) mask.enabled = !visible;
            if (changed && VisibilityChanged != null)
                foreach (System.Action<bool> handler in VisibilityChanged.GetInvocationList())
                    try { handler(visible); } catch (System.Exception error) { Debug.LogException(error, this); }
        }
        private void OnDestroy()
        {
            if (originalForceOff == null) return;
            for (int i = 0; i < content.Length; i++)
                if (OwnsContentVisibility(i)) content[i].forceRenderingOff = originalForceOff[i];
        }
    }
}
