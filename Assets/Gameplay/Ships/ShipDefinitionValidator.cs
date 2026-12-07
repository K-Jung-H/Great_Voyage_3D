using System;
using System.Collections.Generic;
using GreatVoyage.Zones;
using UnityEngine;

namespace GreatVoyage.Ships
{
    public static class ShipDefinitionValidator
    {
        public static bool Validate(ShipDefinition definition, List<string> errors)
        {
            errors.Clear();
            if (string.IsNullOrWhiteSpace(definition.ShipTypeId))
                errors.Add("Ship Type ID is empty.");
            if (definition.Spaces.Count == 0)
            {
                errors.Add("No spaces registered.");
                return false;
            }

            var byType = new Dictionary<ShipSpaceType, ShipSpaceDefinition>();
            var portalMaps = new Dictionary<ShipSpaceType, Dictionary<string, ZonePortal>>();
            foreach (var entry in definition.Spaces)
            {
                string context = entry.type.ToString();
                if (!ValidType(entry.type))
                    errors.Add(context + ": unassigned/unknown space type.");
                if (!byType.TryAdd(entry.type, entry.prefab))
                {
                    errors.Add(context + ": duplicate space type.");
                    continue;
                }

                if (!entry.prefab)
                {
                    errors.Add(context + ": missing space prefab.");
                    continue;
                }

                var space = entry.prefab;
                if (space.SpaceType != entry.type)
                    errors.Add(context + ": prefab declares " + space.SpaceType + ".");
                if (space.transform.parent)
                    errors.Add(context + ": reference must be the space prefab root.");
                if (!space.gameObject.activeSelf || !space.enabled)
                    errors.Add(context + ": space is disabled.");
                var zones = space.GetComponentsInChildren<SimulationZone>(true);
                if (zones.Length != 1 || zones[0].gameObject != space.gameObject)
                    errors.Add(context + ": expected exactly one SimulationZone on the root.");
                var portals = new Dictionary<string, ZonePortal>(StringComparer.Ordinal);
                portalMaps.Add(entry.type, portals);
                foreach (var portal in space.Portals)
                {
                    string label = context + "/" + portal.name;
                    if (string.IsNullOrWhiteSpace(portal.PortalId))
                    {
                        errors.Add(label + ": empty Portal ID.");
                        continue;
                    }

                    if (!portals.TryAdd(portal.PortalId, portal))
                        errors.Add(label + ": duplicate Portal ID '" + portal.PortalId + "'.");
                    if (portal.GetComponentInParent<ShipSpaceDefinition>(true) != space)
                        errors.Add(label + ": belongs to a nested space.");
                    if (!portal.enabled || !ActiveToRoot(portal.transform, space.transform))
                        errors.Add(label + ": portal is disabled.");
                    if (!ValidType(portal.DestinationSpace))
                        errors.Add(label + ": unassigned/unknown destination space.");
                    if (string.IsNullOrWhiteSpace(portal.DestinationPortalId))
                        errors.Add(label + ": empty destination Portal ID.");
                    if (!Finite(portal.ArrivalLocalPosition) || !Finite(portal.ArrivalLocalForward) || Vector3.ProjectOnPlane(portal.ArrivalLocalForward, Vector3.up).sqrMagnitude < .0001f)
                        errors.Add(label + ": invalid arrival position/direction.");
                    if (space.Zone && !space.Zone.LocalBounds.Contains(space.transform.InverseTransformPoint(portal.ArrivalWorldPosition)))
                        errors.Add(label + ": arrival position lies outside its space bounds.");
                }
            }

            foreach (var pair in portalMaps)
                foreach (var portal in pair.Value.Values)
                {
                    string label = pair.Key + "/" + portal.PortalId;
                    if (!byType.TryGetValue(portal.DestinationSpace, out var target) || !target)
                    {
                        errors.Add(label + ": destination space is not prepared: " + portal.DestinationSpace + ".");
                        continue;
                    }

                    if (string.IsNullOrWhiteSpace(portal.DestinationPortalId) || !portalMaps.TryGetValue(portal.DestinationSpace, out var targets) || !targets.ContainsKey(portal.DestinationPortalId))
                        errors.Add(label + ": destination portal not found: " + portal.DestinationSpace + "/" + portal.DestinationPortalId + ".");
                }

            return errors.Count == 0;
        }

        private static bool ValidType(ShipSpaceType type) => type != ShipSpaceType.Unassigned && Enum.IsDefined(typeof(ShipSpaceType), type);
        private static bool Finite(Vector3 p) => float.IsFinite(p.x) && float.IsFinite(p.y) && float.IsFinite(p.z);
        private static bool ActiveToRoot(Transform item, Transform root)
        {
            for (var current = item; current; current = current.parent)
            {
                if (!current.gameObject.activeSelf)
                    return false;
                if (current == root)
                    return true;
            }

            return false;
        }
    }
}
