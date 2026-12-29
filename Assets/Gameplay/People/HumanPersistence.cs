using System;
using System.Collections.Generic;
using GreatVoyage.Items;
using GreatVoyage.Movement;
using GreatVoyage.Navigation;
using GreatVoyage.Zones;

namespace GreatVoyage.People
{
    public sealed partial class HumanRegistry
    {
        public PopulationSnapshot Capture(ZoneSceneLoader zones)
        {
            if (!zones || !zones.Ready || zones.Population != this)
                throw new InvalidOperationException("Population requires a ready ship.");
            var ship = zones.Ship;
            var data = new PopulationSnapshot
            {
                version = 2, playerId = Player.Id, inventory = ship.CaptureInventory()
            };
            var aboard = new HashSet<string>();
            ActorRecord Pose(PlanarActor actor)
            {
                aboard.Add(actor.Human.Id);
                var row = new ActorRecord
                {
                    person = actor.Human.Id, zone = actor.CurrentSpace.Id, position = actor.SpacePosition,
                    forward = actor.SpaceFacing
                };
                data.aboard.Add(row);
                return row;
            }

            Pose(zones.Player.GetComponent<PlanarActor>());
            var deliveries = new HashSet<string>();
            foreach (var order in data.inventory.deliveries)
                deliveries.Add(order.crew);
            foreach (var member in ship.Crew.Members)
            {
                var motion = member.Movement;
                var row = Pose(motion.Actor);
                member.StateMachine.CaptureBehavior(row);
                if ((member.Work.Collecting || member.Work.Requested == WorkingType.Transport ||
                    motion.Actor.AssignedWork == WorkingType.Transport) && !deliveries.Contains(row.person))
                {
                    row.command = CommandType.Autonomous;
                    continue;
                }
                if (member.Work.Active)
                {
                    row.furniture = member.Work.FurnitureId;
                    row.work = member.Work.Requested;
                }
                else if (motion.Actor.AssignedWork != WorkingType.None)
                {
                    row.furniture = motion.Actor.Assignment.Item.InstanceId;
                    row.work = motion.Actor.AssignedWork;
                }
                else if (motion.Destination && motion.Actor.Assignment == null)
                {
                    row.destination = motion.Destination.Id;
                    row.goal = motion.Goal;
                    row.moving = motion.Active;
                }
            }
            foreach (var person in People)
            {
                var role = AffiliationOf(person);
                if (role != null && role.Ship != ship)
                    throw new InvalidOperationException("Multiple ship populations are not supported.");
                data.people.Add(HumanSnapshot.Capture(person, role));
                if (!aboard.Contains(person.Id))
                    data.inventory.Add("crew", person.Id, person.Inventory);
                foreach (var entry in person.Career.History)
                    data.history.Add(new ParticipationRecord { person = person.Id, voyage = entry.Voyage.Id,
                        rank = entry.RankId, isPrivate = entry.IsPrivate });
            }
            foreach (var pair in presets)
                data.presets.Add(new PresetRecord { preset = pair.Key, person = pair.Value });
            foreach (var v in voyages.Values)
                data.voyages.Add(new VoyageRecord { id = v.Id, ship = v.ShipId, origin = v.Origin,
                    destination = v.Destination, departure = v.Departure, arrival = v.Arrival, result = v.Result });
            Relationships.Capture(data.relations);
            data.personCount = data.people.Count;
            data.presetCount = data.presets.Count;
            data.aboardCount = data.aboard.Count;
            data.relationCount = data.relations.Count;
            data.voyageCount = data.voyages.Count;
            data.participationCount = data.history.Count;
            return data;
        }

        public bool TryRestore(ZoneSceneLoader zones, PopulationSnapshot data, out string error)
        {
            if (!zones || !zones.Ready || zones.Population != this || data?.inventory?.layout == null ||
                (data.version != 1 && data.version != 2) || data.people?.Count != data.personCount || data.presets?.Count != data.presetCount ||
                data.relations?.Count != data.relationCount || data.voyages?.Count != data.voyageCount ||
                data.history?.Count != data.participationCount || data.aboard?.Count != data.aboardCount)
            {
                error = "Incomplete population snapshot or incompatible world.";
                return false;
            }

            using var candidate = new PopulationRestore(zones, data);
            try
            {
                candidate.Read(rules, items);
            }
            catch (ArgumentException exception)
            {
                error = exception.Message;
                return false;
            }
            return zones.Ship.Grid.TryRestoreInventory(new InventoryRestore(zones.Ship, data.inventory, candidate), out error);
        }

        internal void Adopt(PopulationRestore candidate)
        {
            people = candidate.People;
            presets = candidate.Presets;
            affiliations = candidate.Roles;
            voyages = candidate.Voyages;
            Relationships = candidate.Relations;
            Player = candidate.Player;
        }
    }
}
