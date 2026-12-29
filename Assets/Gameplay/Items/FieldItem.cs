using GreatVoyage.Movement;
using GreatVoyage.Zones;
using UnityEngine;

namespace GreatVoyage.Items
{
    public sealed class FieldItem : MonoBehaviour
    {
        private const float Reach = 1.35f;
        private const float Spacing = .75f;
        private Inventory contents;
        private SphereCollider area;
        private FieldItemView view;

        public string InstanceId { get; private set; }
        public SimulationZone Zone { get; private set; }
        public ItemStack Stack => contents[0];
        public Vector3 LocalPosition => transform.localPosition;

        private static bool FindPosition(PlanarActor actor, out Vector3 point)
        {
            var zone = actor.CurrentSpace;
            var origin = actor.transform.position;
            var up = zone.transform.up;
            var forward = Vector3.ProjectOnPlane(actor.Facing, up).normalized;
            for (int i = 0; i < 8; i++)
            {
                int offset = i % 2 == 0 ? i / 2 : -(i + 1) / 2;
                var direction = Quaternion.AngleAxis(offset * 45f, up) * forward;
                if (!actor.TryGetArrival(origin + direction * 1.1f, out var candidate) ||
                    !zone.Contains(candidate) || (candidate - origin).sqrMagnitude > Reach * Reach)
                    continue;

                bool available = true;
                foreach (var other in zone.FieldItems)
                {
                    if ((other.transform.position - candidate).sqrMagnitude < Spacing * Spacing)
                    {
                        available = false;
                        break;
                    }
                }
                if (available)
                {
                    point = candidate;
                    return true;
                }
            }
            point = default;
            return false;
        }

        internal static bool TryDrop(PlanarActor actor, Camera camera, int slot, ItemStack expected, int count,
            out FieldItem item)
        {
            item = null;
            if (!actor || !actor.MovementReady || !actor.CurrentSpace || !camera || actor.Inventory == null ||
                expected.IsEmpty || count < 1 || count > expected.Count || !FindPosition(actor, out var point))
                return false;

            var catalog = actor.Inventory.Catalog;
            var sprite = catalog[expected.ItemIndex].FieldSprite;
            if (!sprite)
                return false;

            var obj = new GameObject("Field Item");
            var drop = Prepare(obj, actor.CurrentSpace, actor.CurrentSpace.transform.InverseTransformPoint(point),
                System.Guid.NewGuid().ToString("N"), camera, new Inventory(catalog, 1), sprite, count);
            var result = InventoryTransfer.Move(actor.Inventory, slot, expected, drop.contents, 0, default, count);
            if (result.Moved == 0)
            {
                Destroy(obj);
                return false;
            }
            item = drop;
            drop.grace = actor.IsPlayer ? 5 : 0;
            obj.SetActive(true);
            return true;
        }

        internal static FieldItem Prepare(GameObject obj, SimulationZone zone, Vector3 local, string id,
            Camera camera, Inventory inventory, Sprite sprite, int count)
        {
            obj.SetActive(false);
            obj.layer = LayerMask.NameToLayer("Ignore Raycast");
            var drop = obj.AddComponent<FieldItem>();
            drop.InstanceId = id;
            drop.Zone = zone;
            obj.transform.SetParent(zone.transform, false);
            obj.transform.localPosition = local;
            drop.contents = inventory;
            drop.area = obj.AddComponent<SphereCollider>();
            drop.area.isTrigger = true;
            drop.area.radius = Reach;
            drop.view = obj.AddComponent<FieldItemView>();
            drop.view.Build(camera, sprite, count);
            return drop;
        }

        private float grace;
        private PlanarActor collector;

        internal bool CanClaim(PlanarActor actor) =>
            actor && isActiveAndEnabled && !Stack.IsEmpty && (!collector || collector == actor);

        internal bool TryClaim(PlanarActor actor)
        {
            if (!CanClaim(actor))
                return false;
            collector = actor;
            return true;
        }

        internal void ReleaseClaim(PlanarActor actor)
        {
            if (collector == actor)
                collector = null;
        }

        internal bool Available => isActiveAndEnabled && grace <= 0 && !collector && !Stack.IsEmpty;

        private void Update()
        {
            if (grace > 0)
                grace -= GameTime.DeltaFor(PauseTarget.Crew);
        }

        private void OnEnable()
        {
            Zone.FieldItems.Add(this);
            Zone.VisibilityChanged += view.SetVisible;
            view.SetVisible(Zone.IsVisible);
        }

        private void OnDisable()
        {
            if (Zone)
            {
                Zone.FieldItems.Remove(this);
                Zone.VisibilityChanged -= view.SetVisible;
            }
        }

        public bool InRange(PlanarActor actor)
        {
            if (!actor || !actor.MovementReady || !isActiveAndEnabled || !area.enabled ||
                actor.CurrentSpace != Zone || Stack.IsEmpty)
                return false;
            var feet = actor.transform.position;
            return area.ClosestPoint(feet) == feet;
        }

        internal static FieldItem Nearest(PlanarActor actor)
        {
            FieldItem best = null;
            float distance = float.PositiveInfinity;
            foreach (var item in actor.CurrentSpace.FieldItems)
            {
                float next = (item.transform.position - actor.transform.position).sqrMagnitude;
                if (next < distance && item.InRange(actor))
                {
                    best = item;
                    distance = next;
                }
            }
            return best;
        }

        internal bool HitSprite(Ray ray, out float distance) => view.HitSprite(ray, out distance);

        internal void Focus(bool value)
        {
            view.Focus(value);
        }

        public int TryCollect(PlanarActor actor)
        {
            if (GameTime.IsPaused(PauseTarget.Interaction) || !InRange(actor) || actor.Inventory == null)
                return 0;

            var result = InventoryTransfer.MoveToFreeSpace(contents, 0, Stack, actor.Inventory, actor.IsPlayer ? Stack.Count : Mathf.Min(Stack.Count, actor.Human.MaxCarryAmount), true);
            if (Stack.IsEmpty)
            {
                gameObject.SetActive(false);
                Destroy(gameObject);
            }
            else
            {
                view.ShowCount(Stack.Count, result.Moved == 0);
            }
            return result.Moved;
        }
    }
}
