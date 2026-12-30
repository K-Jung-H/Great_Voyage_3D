using System;
using System.Collections.Generic;
using GreatVoyage.Items;
using GreatVoyage.Ships;
using GreatVoyage.Zones;

namespace GreatVoyage.People
{
    public sealed partial class HumanRegistry
    {
        public PopulationSnapshot Capture(ZoneSceneLoader zones)
        {
            if (!zones || !zones.Ready || zones.Population != this)
                throw new InvalidOperationException("Population requires a ready ship.");
            var data = new PopulationSnapshot { inventory = zones.Ship.CaptureInventory() };
            var crew = zones.Ship.CaptureCrew(zones, data.inventory);
            data.aboard = crew.aboard;
            data.aboardCount = crew.count;
            CapturePeople(zones.Ship, crew, data.inventory, data);
            return data;
        }

        internal PopulationData CapturePeople(ShipInstance ship, CrewSnapshot crew, InventoryData inventory,
            PopulationData data = null)
        {
            data ??= new PopulationData();
            data.version = 2;
            data.playerId = Player.Id;
            var aboard = new HashSet<string>();
            foreach (var actor in crew.aboard)
                aboard.Add(actor.person);
            foreach (var person in People)
            {
                var role = AffiliationOf(person);
                if (role != null && role.Ship != ship)
                    throw new InvalidOperationException("Multiple ship populations are not supported.");
                data.people.Add(HumanSnapshot.Capture(person, role));
                if (!aboard.Contains(person.Id))
                    inventory.Add("crew", person.Id, person.Inventory);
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
            data.relationCount = data.relations.Count;
            data.voyageCount = data.voyages.Count;
            data.participationCount = data.history.Count;
            return data;
        }

        public bool TryRestore(ZoneSceneLoader zones, PopulationSnapshot data, out string error)
        {
            if (!zones || !zones.Ready || zones.Population != this || data?.inventory?.layout == null)
            {
                error = "Missing ship or population.";
                return false;
            }
            var crew = new CrewSnapshot { count = data.aboardCount, aboard = data.aboard };
            return zones.Ship.RestorePeople(zones, data, crew, data.inventory.layout, data.inventory, out error);
        }

        internal void ReadPeople(PopulationData data, PopulationRestore candidate)
        {
            if (data == null || data.version is not (1 or 2) || data.people?.Count != data.personCount ||
                data.presets?.Count != data.presetCount || data.relations?.Count != data.relationCount ||
                data.voyages?.Count != data.voyageCount || data.history?.Count != data.participationCount)
                throw new ArgumentException("Incomplete population snapshot.");
            candidate.Read(rules, items);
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
