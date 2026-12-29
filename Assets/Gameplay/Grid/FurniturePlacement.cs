using GreatVoyage.Zones;
using GreatVoyage.Movement;
using UnityEngine;
using UnityEngine.Serialization;

namespace GreatVoyage.Grid
{
    public sealed class FurniturePlacement : MonoBehaviour
    {
        internal const float InteractionDistance = 1.5f;
        private const float HalfViewAngle = 45f;
        [SerializeField] private string instanceId;
        [FormerlySerializedAs("<Definition>k__BackingField"), SerializeField]
        private FurnitureDefinition definition;
        [FormerlySerializedAs("<Anchor>k__BackingField"), SerializeField]
        private Vector3Int anchor;
        [FormerlySerializedAs("<Turns>k__BackingField"), SerializeField, Range(0, 3)]
        private int turns;
        private FurnitureState.Entry entry;
        private FurnitureDefinition boundDefinition;
        private Collider[] shapes;
        public string InstanceId => entry?.InstanceId ?? instanceId;
        public FurnitureDefinition Definition => entry != null ? boundDefinition : definition;
        public string TypeId => entry?.TypeId ?? (definition ? definition.TypeId : null);
        public Vector3Int Anchor => entry?.Anchor ?? anchor;
        public int Turns => entry?.Turns ?? turns;
        public ShipCellGrid Owner { get; private set; }
        public SimulationZone Zone { get; private set; }
        public int CurrentHp { get; private set; }
        public FurnitureStateMachine Machine { get; private set; }
        public Items.Inventory Storage { get; private set; }
        public Items.Inventory FoodStorage { get; private set; }
        internal bool HasStock => Storage?.Occupied > 0 || FoodStorage?.Occupied > 0;
        internal string PrimaryKey => FoodStorage == null ? "main" : "ingredient";

        public bool CanAccessStorage(Movement.PlanarActor actor)
        {
            return actor && Storage != null && Machine != null && Machine.IsWorking(actor) &&
                Machine.GetWork(actor) == Movement.WorkingType.Transport && InRange(actor);
        }

        internal void RetainStorage(Items.Inventory storage, Items.Inventory food)
        {
            Storage = storage;
            FoodStorage = food;
        }
        public Collider InteractionArea { get; private set; }
        public FurnitureFootprint Footprint { get; private set; }
        internal Renderer[] PickSurfaces { get; private set; }

        public bool InRange(PlanarActor actor)
        {
            return TryScore(actor, out _);
        }

        internal bool TryScore(PlanarActor actor, out float score)
        {
            score = 0;
            if (!actor || !actor.MovementReady || !Zone || actor.CurrentSpace != Zone || !actor.Body)
                return false;
            if (!InteractionArea)
                return InView(actor, out score);
            if (!InteractionArea.enabled || !InteractionArea.gameObject.activeInHierarchy)
                return false;

            var body = actor.Body;
            if (!Physics.ComputePenetration(body, body.transform.position, body.transform.rotation,
                InteractionArea, InteractionArea.transform.position, InteractionArea.transform.rotation, out _, out _))
                return false;

            var direction = Vector3.ProjectOnPlane(transform.position - actor.transform.position, Zone.transform.up);
            score = .7f * Vector3.Angle(actor.Facing, direction) / 180f + .3f * direction.magnitude / InteractionDistance;
            return true;
        }

        private bool InView(PlanarActor actor, out float score)
        {
            var up = Zone.transform.up;
            var origin = actor.transform.position + up * (actor.BodyHeight * .5f);
            return CanSee(origin, actor.Facing, actor.TerrainLayers, out score);
        }

        internal Vector3 NearestPoint(Vector3 origin)
        {
            var target = transform.position;
            float distance = float.PositiveInfinity;
            foreach (var shape in shapes)
            {
                if (!shape || !shape.enabled || shape.isTrigger || !shape.gameObject.activeInHierarchy)
                    continue;

                var point = shape.ClosestPoint(origin);
                float squared = (point - origin).sqrMagnitude;
                if (squared < distance)
                {
                    target = point;
                    distance = squared;
                }
            }

            return target;
        }

        internal bool CanSee(Vector3 origin, Vector3 facing, int terrainLayers, out float score)
        {
            score = 0;
            var target = NearestPoint(origin);
            var direction = Vector3.ProjectOnPlane(target - origin, Zone.transform.up);
            float angle = Vector3.Angle(facing, direction);
            if (direction.sqrMagnitude > InteractionDistance * InteractionDistance || angle > HalfViewAngle)
                return false;

            score = .7f * angle / HalfViewAngle + .3f * direction.magnitude / InteractionDistance;
            return !Physics.Linecast(origin, target, out var hit, terrainLayers | ActorMovementProfile.EquipmentMask,
                QueryTriggerInteraction.Ignore) || hit.collider.GetComponentInParent<FurniturePlacement>() == this;
        }

        public int ApplyDamage(int amount)
        {
            if (Machine == null || GameTime.IsPaused(PauseTarget.Furniture) || amount <= 0 || CurrentHp == 0)
                return 0;

            int applied = Mathf.Min(CurrentHp, amount);
            CurrentHp -= applied;
            Machine.RefreshDemand();
            return applied;
        }

        internal void ApplyRepair(int amount)
        {
            if (Machine == null || CurrentHp == 0 || amount <= 0 || GameTime.IsPaused(PauseTarget.Furniture))
                return;

            CurrentHp += Mathf.Min(Definition.MaxHp - CurrentHp, amount);
            Machine.RefreshDemand();
        }

        public bool RestoreAtShipyard()
        {
            if (Machine == null || CurrentHp == Definition.MaxHp)
                return false;

            CurrentHp = Definition.MaxHp;
            Machine.RefreshDemand();
            return true;
        }

        internal void Bind(ShipCellGrid owner, FurnitureState.Entry state,
            FurnitureDefinition type, SimulationZone zone)
        {
            bool initialize = entry == null;
            bool relocated = !initialize && (Zone != zone || Anchor != state.Anchor || Turns != state.Turns);
            entry = state;
            boundDefinition = type;
            Owner = owner;
            Zone = zone;
            if (relocated)
            {
                Machine?.Relocated();
            }
            if (!initialize)
                return;

            Footprint = GetComponent<FurnitureFootprint>();
            bool solid = false;
            shapes = GetComponentsInChildren<Collider>(true);
            foreach (var shape in shapes)
            {
                if (shape.isTrigger)
                {
                    InteractionArea = shape;
                }
                else if (shape.enabled)
                {
                    solid = true;
                }
            }
            PickSurfaces = solid ? null : GetComponentsInChildren<Renderer>(true);
            CurrentHp = type.MaxHp;
            if (type.StorageSlots > 0)
            {
                if (type is CookingDefinition cooking)
                {
                    Storage = new Items.Inventory(owner.Catalog.Items, type.StorageSlots) { DepositFilter = owner.Catalog.Recipes.Accepts };
                    FoodStorage = new Items.Inventory(owner.Catalog.Items, cooking.FoodSlots, item => item.FoodStorage);
                }
                else
                    Storage = new Items.Inventory(owner.Catalog.Items, type.StorageSlots);
            }
            if (!type.IsDecorative)
            {
                Machine = type.CreateMachine(this);
                Machine.RefreshDemand();
            }
        }

        internal void RestoreWork(FurnitureRecord record, System.Collections.Generic.Dictionary<string, Movement.PlanarActor> actors)
        {
            CurrentHp = record.hp;
            Machine?.Restore(record, actors);
        }

        internal void Unbind()
        {
            Machine?.Close();
            Machine = null;
            Storage = FoodStorage = null;
            InteractionArea = null;
            PickSurfaces = null;
            entry = null;
            boundDefinition = null;
            Owner = null;
            Zone = null;
        }

        private void LateUpdate()
        {
            if (Machine is CookingStateMachine cooking && cooking.PendingDelivery && CurrentHp > 0 &&
                !GameTime.IsPaused(PauseTarget.Furniture))
                cooking.Deliver();
        }

        private void OnDestroy()
        {
            Machine?.Close();
            if (Owner)
            {
                Owner.NotifyFurnitureDestroyed(InstanceId, this);
            }
        }
    }
}
