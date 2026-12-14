using System;
using System.Collections.Generic;
using GreatVoyage.Zones;
using UnityEngine;

namespace GreatVoyage.Ships
{
    // Shared authoring source for per-ship runtime space construction and portal resolution.
    [DisallowMultipleComponent]
    public sealed class ShipDefinition : MonoBehaviour
    {
        [Serializable]
        public struct Space
        {
            public ShipSpaceType type;
            public ShipSpaceDefinition prefab;
        }

        [SerializeField]
        private string shipTypeId;
        [SerializeField]
        private Space[] spaces = Array.Empty<Space>();
        public string ShipTypeId => shipTypeId;
        public IReadOnlyList<Space> Spaces => Array.AsReadOnly(spaces ?? Array.Empty<Space>());
        public bool Validate(List<string> errors) => ShipDefinitionValidator.Validate(this, errors);
    }
}
