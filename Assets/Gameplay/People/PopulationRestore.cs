using System;
using System.Collections.Generic;
using GreatVoyage.Items;
using GreatVoyage.Movement;
using GreatVoyage.Navigation;
using GreatVoyage.Zones;
using UnityEngine;

namespace GreatVoyage.People
{
    internal sealed class PopulationRestore : IDisposable
    {
        private readonly PopulationData data;
        private readonly ZoneSceneLoader zones;
        private readonly CrewGroup staged = new();
        private readonly Dictionary<string, ActorRecord> poses = new();
        private readonly Dictionary<string, SimulationZone> spaces = new();
        private readonly PlanarActor captain;
        private SimulationZone original;
        private Vector3 position, facing;
        private bool intent, moving;

        internal readonly Dictionary<string, Human> People = new();
        internal readonly Dictionary<string, string> Presets = new();
        internal readonly Dictionary<Human, CrewAffiliation> Roles = new();
        internal readonly Dictionary<string, Voyage> Voyages = new();
        internal readonly RelationshipRegistry Relations;
        internal Human Player => People[data.playerId];
        internal IReadOnlyList<CrewGroup.Member> Members => staged.Members;

        internal PopulationRestore(ZoneSceneLoader zones, PopulationData data)
        {
            this.data = data;
            this.zones = zones;
            captain = zones.Player.GetComponent<PlanarActor>();
            Relations = new RelationshipRegistry(zones.Population);
        }

        internal void Read(HumanDefinition rules, ItemCatalog items)
        {
            foreach (var row in data.people)
            {
                if (row == null)
                    throw new ArgumentException("Missing person.");
                var person = row.Read(row.id == data.playerId, rules, items);
                People.Add(person.Id, person);
                if (string.IsNullOrEmpty(row.ship))
                    continue;
                if (row.ship != zones.Ship.Grid.OwnerId)
                    throw new ArgumentException("Unknown ship.");
                Roles.Add(person, new CrewAffiliation(person, zones.Ship)
                {
                    RankId = string.IsNullOrEmpty(row.rank) ? null : row.rank, MainWork = row.mainWork
                });
            }
            if (!People.ContainsKey(data.playerId))
                throw new ArgumentException("Missing player.");
            var used = new HashSet<string>();
            foreach (var row in data.presets)
            {
                if (row == null || rules.Presets.Find(row.preset) == null || !People.ContainsKey(row.person) ||
                    row.person == data.playerId || !used.Add(row.person))
                    throw new ArgumentException("Invalid preset history.");
                Presets.Add(row.preset, row.person);
            }
            foreach (var row in data.relations)
                Relations.Read(row, People, data.playerId);
            foreach (var row in data.voyages)
            {
                if (row == null)
                    throw new ArgumentException("Missing voyage.");
                var voyage = new Voyage(row.id, row.ship, row.origin, row.destination, row.departure, row.arrival, row.result);
                if (!voyage.Valid)
                    throw new ArgumentException("Invalid voyage.");
                Voyages.Add(row.id, voyage);
            }
            foreach (var row in data.history)
            {
                if (row == null || !People.TryGetValue(row.person, out var person) ||
                    !Voyages.TryGetValue(row.voyage, out var voyage) ||
                    !person.Career.Record(voyage, row.rank, row.isPrivate))
                    throw new ArgumentException("Invalid participation.");
            }
        }

        internal void ReadCrew(CrewSnapshot crew)
        {
            if (crew == null || crew.aboard?.Count != crew.count)
                throw new ArgumentException("Incomplete crew snapshot.");
            foreach (var space in zones.Ship.Zones)
                spaces.Add(space.Id, space);
            foreach (var row in crew.aboard)
            {
                if (row == null || !People.TryGetValue(row.person, out var person) ||
                    (person != Player && !Roles.ContainsKey(person)) ||
                    !spaces.TryGetValue(row.zone, out var space) || !space.LocalBounds.Contains(row.position) ||
                    !(row.forward.sqrMagnitude is > .9f and < 1.1f) || Mathf.Abs(row.forward.y) > .01f ||
                    !Enum.IsDefined(typeof(WorkingType), row.work) ||
                    (row.work == WorkingType.None) != string.IsNullOrEmpty(row.furniture) ||
                    (person == Player && row.work != WorkingType.None))
                    throw new ArgumentException("Invalid actor or work target.");
                if (!string.IsNullOrEmpty(row.destination) &&
                    (person == Player || row.work != WorkingType.None ||
                    !spaces.TryGetValue(row.destination, out var end) || !end.LocalBounds.Contains(row.goal)))
                    throw new ArgumentException("Invalid movement target.");
                if (data.version == 2 && person != Player)
                    ValidateBehavior(row);
                poses.Add(row.person, row);
            }
            if (!poses.ContainsKey(data.playerId))
                throw new ArgumentException("Missing player position.");
        }

        private static void ValidateBehavior(ActorRecord row)
        {
            static bool ValidTask(string id, WorkingType type) => string.IsNullOrEmpty(id)
                ? type == WorkingType.None : type is WorkingType.Fishing or WorkingType.Repair or WorkingType.Cooking or WorkingType.Transport;

            if (!Enum.IsDefined(typeof(CommandType), row.command) ||
                (row.command == CommandType.Forced ? !CrewStateMachine.TryReadSource(row.forceSource, out _) :
                    !string.IsNullOrEmpty(row.forceSource)) ||
                !Enum.IsDefined(typeof(LivingType), row.interruptedBy) ||
                !ValidTask(row.interruptedFurniture, row.interruptedWork) ||
                !ValidTask(row.stalledFurniture, row.stalledWork) ||
                row.hasSlot && (row.interruptedWork == WorkingType.None || !float.IsFinite(row.localSlot.sqrMagnitude)) ||
                !(row.retryDelay >= 0 && row.retryDelay <= 3) ||
                (row.retryDelay > 0) != (row.stalledWork != WorkingType.None) ||
                !(row.searchDelay >= 0 && row.searchDelay <= 1.31f) ||
                !(row.restTime >= 0 && float.IsFinite(row.restTime)) ||
                !(row.wanderRemaining >= 0 && row.wanderRemaining <= 3) ||
                row.wanderRemaining > 0 && (row.command != CommandType.Autonomous || !row.moving || row.destination != row.zone) ||
                row.moving && string.IsNullOrEmpty(row.destination))
                throw new ArgumentException("Invalid crew behavior.");
        }

        private void Place(PlanarActor actor, ActorRecord row)
        {
            var space = spaces[row.zone];
            actor.RestorePose(space, row.position, row.forward);
        }

        internal void Stage()
        {
            var template = captain.GetComponentInChildren<ActorSpriteView>(true);
            foreach (var row in poses.Values)
            {
                if (row.person == data.playerId)
                    continue;
                var actor = CrewGroup.CreateActor(captain.Profile);
                try
                {
                    actor.Human = People[row.person];
                    Place(actor, row);
                    staged.Add(zones.Ship, actor, template, Roles[actor.Human], zones.Population.Rules);
                }
                catch
                {
                    actor.gameObject.SetActive(false);
                    UnityEngine.Object.Destroy(actor.gameObject);
                    throw;
                }
            }
        }

        internal void BindActors(Dictionary<string, PlanarActor> actors)
        {
            original = captain.CurrentSpace;
            position = captain.SpacePosition;
            facing = captain.SpaceFacing;
            intent = captain.HasIntent;
            moving = captain.IsMoving;
            Place(captain, poses[data.playerId]);
            actors.Add(data.playerId, captain);
            foreach (var member in Members)
                actors.Add(member.Human.Id, member.Movement.Actor);
            foreach (var actor in actors.Values)
            {
                var point = actor.transform.position;
                if (!actor.TryRestoreGround(point, out var floor) ||
                    Vector3.Distance(point, floor) > actor.MaxStep + .01f)
                    throw new ArgumentException("Invalid actor placement.");
            }
        }

        internal void ValidateWorkers(Dictionary<string, PlanarActor> remaining,
            Grid.FurnitureLayout layout, InventoryData inventory)
        {
            var ship = zones.Ship;
            foreach (var entry in layout.furniture)
            {
                foreach (var work in entry.work)
                {
                    if (string.IsNullOrEmpty(work.actorId))
                        continue;
                    if (!poses.TryGetValue(work.actorId, out var row) || remaining.ContainsKey(work.actorId) ||
                        row.person != data.playerId && (row.furniture != entry.instance_id || row.work != work.state))
                        throw new ArgumentException("Unresolved furniture worker.");
                }
            }
            foreach (var row in poses.Values)
            {
                if (row.work != WorkingType.None && (!ship.Grid.TryGetFurniture(row.furniture, out var item) ||
                    !item.Definition.CrewInteractable || item.Machine == null || item.Machine.Required(row.work) == 0))
                    throw new ArgumentException("Unavailable work target.");
            }
            var orders = new HashSet<string>();
            foreach (var order in inventory.deliveries)
            {
                var row = poses[order.crew];
                if (data.version == 2 && row.command != (order.automatic ? CommandType.Autonomous : CommandType.Direct))
                    throw new ArgumentException("Delivery command mismatch.");
                if (order.field ? row.work != WorkingType.None || !string.IsNullOrEmpty(row.destination) :
                    row.work != WorkingType.Transport || row.furniture != order.target)
                    throw new ArgumentException("Conflicting delivery target.");
                orders.Add(order.crew);
            }
            foreach (var row in poses.Values)
            {
                if (row.work == WorkingType.Transport && !orders.Contains(row.person))
                    throw new ArgumentException("Missing storage order.");
            }
        }

        internal void Commit()
        {
            zones.Ship.Crew.ReplaceWith(staged);
            zones.Population.Adopt(this);
            captain.Human = Player;
            original = null;
        }

        internal void Resume()
        {
            zones.SetCurrent(captain.CurrentSpace);
            foreach (var member in zones.Ship.Crew.Members)
            {
                var row = poses[member.Human.Id];
                member.StateMachine.RestoreBehavior(row, data.version == 1);
            }
        }

        public void Dispose()
        {
            staged.Clear();
            if (!original)
                return;
            captain.RestorePose(original, position, facing, intent, moving);
        }
    }
}
