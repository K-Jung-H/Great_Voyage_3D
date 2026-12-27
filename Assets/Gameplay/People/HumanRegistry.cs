using System;
using System.Collections.Generic;
using GreatVoyage.Items;
using GreatVoyage.Ships;
using UnityEngine;

namespace GreatVoyage.People
{
    public sealed class CrewAffiliation
    {
        public Human Human { get; }
        public ShipInstance Ship { get; }
        public string RankId { get; internal set; }
        public Movement.WorkingType MainWork { get; internal set; }

        internal CrewAffiliation(Human human, ShipInstance ship)
        {
            Human = human;
            Ship = ship;
        }
    }

    [DisallowMultipleComponent]
    public sealed partial class HumanRegistry : MonoBehaviour
    {
        [SerializeField] private GameRule gameRule;
        internal GameRule Rules => gameRule;
        private Dictionary<string, Human> people = new();
        private Dictionary<string, string> presets = new();
        private Dictionary<Human, CrewAffiliation> affiliations = new();
        private Dictionary<string, Voyage> voyages = new();
        private readonly System.Random random = new();
        private ItemCatalog items;
        private HumanDefinition rules;

        public RelationshipRegistry Relationships { get; private set; }
        public Human Player { get; private set; }
        public IEnumerable<Human> People => people.Values;
        public Human Find(string id) => id != null && people.TryGetValue(id, out var human) ? human : null;
        public Human FromPreset(string id) => id != null && presets.TryGetValue(id, out var key) ? Find(key) : null;

        internal void Initialize(ItemCatalog catalog)
        {
            if (Player != null)
            {
                if (catalog != items)
                    throw new InvalidOperationException("World item catalog changed.");
                return;
            }

            if (!gameRule || !gameRule.Humans)
                throw new InvalidOperationException("Missing human definition.");
            if (!gameRule.Personality)
                throw new InvalidOperationException("Missing personality rules.");
            gameRule.Personality.Validate();
            rules = gameRule.Humans;
            rules.Validate(catalog);
            items = catalog;
            Relationships = new RelationshipRegistry(this);
            Player = Register(new HumanSeed
            {
                Name = "Captain", OriginPortId = "start", Age = 25,
                Abilities = rules.RollAbilities(null, Vector3Int.zero)
            }, true);
        }

        private Human Register(HumanSeed seed, bool player)
        {
            var human = new Human(seed, items, player, rules);
            people.Add(human.Id, human);
            return human;
        }

        public bool TryCreatePreset(string id, out Human human)
        {
            human = null;
            if (Player == null || string.IsNullOrWhiteSpace(id) || presets.ContainsKey(id))
                return false;
            var seed = rules.Presets.Find(id);
            if (!rules.Generation.Accepts(seed))
                return false;
            human = Register(seed, false);
            presets.Add(id, human.Id);
            return true;
        }

        public Human CreateRandom(string originPortId)
        {
            if (Player == null || string.IsNullOrWhiteSpace(originPortId))
                throw new InvalidOperationException("Missing world or origin port.");
            return Register(rules.Generation.Draw(random, rules, originPortId), false);
        }

        public CrewAffiliation AffiliationOf(Human human) =>
            human != null && affiliations.TryGetValue(human, out var entry) && entry.Ship ? entry : null;

        public Voyage FindVoyage(string id) =>
            id != null && voyages.TryGetValue(id, out var voyage) ? voyage : null;

        public bool TryRecordVoyage(Voyage voyage)
        {
            return voyage != null && voyage.Valid && voyages.TryAdd(voyage.Id, voyage);
        }

        public bool TryRecordParticipation(string voyageId, Human human, string rankId, bool isPrivate = false)
        {
            var voyage = FindVoyage(voyageId);
            return voyage != null && human != null && Find(human.Id) == human &&
                human.Career.Record(voyage, rankId, isPrivate);
        }

        public ShipInstance ShipOf(Human human) => AffiliationOf(human)?.Ship;

        public bool TryEnroll(Human human, ShipInstance ship)
        {
            if (!ship || human == null || human == Player || Find(human.Id) != human || ShipOf(human))
                return false;
            affiliations[human] = new CrewAffiliation(human, ship);
            return true;
        }

        public bool Disembark(Human human)
        {
            var ship = ShipOf(human);
            return ship && ship.Crew.Disembark(human);
        }

        public bool Dismiss(Human human)
        {
            if (!ShipOf(human))
                return false;
            Disembark(human);
            return affiliations.Remove(human);
        }
    }
}
