using System;
using System.Collections.Generic;
using GreatVoyage.Movement;
using GreatVoyage.Zones;
using UnityEngine;

namespace GreatVoyage.Navigation
{
    [DisallowMultipleComponent]
    public sealed class SpaceNavigation : MonoBehaviour
    {
        private readonly Dictionary<string, LocalNavigation> spaces = new(StringComparer.Ordinal);
        public bool Ready { get; private set; }

        public void Initialize(IReadOnlyList<SimulationZone> zones, ActorMovementProfile profile)
        {
            if (Ready)
            {
                throw new InvalidOperationException("Release navigation before initializing it again.");
            }

            try
            {
                foreach (var zone in zones)
                {
                    if (!zone || string.IsNullOrWhiteSpace(zone.Id) || spaces.ContainsKey(zone.Id))
                    {
                        throw new InvalidOperationException("Navigation requires a unique space ID.");
                    }

                    var navigation = new LocalNavigation(zone, profile);
                    spaces.Add(zone.Id, navigation);
                    zone.Changed += navigation.OnSpaceChanged;
                }

                if (!RefreshDirty(out var error))
                {
                    throw new InvalidOperationException(error);
                }

                Ready = true;
            }
            catch
            {
                Release();
                throw;
            }
        }

        public bool TryGet(string zoneId, out LocalNavigation navigation)
        {
            navigation = null;
            return Ready && zoneId != null && spaces.TryGetValue(zoneId, out navigation);
        }

        public bool RefreshPending(out string error)
        {
            if (!Ready)
            {
                error = "Space navigation is not initialized.";
                return false;
            }

            return RefreshDirty(out error);
        }

        private bool RefreshDirty(out string error)
        {
            foreach (var entry in spaces)
            {
                if (!entry.Value.TryRefresh(out error))
                {
                    error = $"Space {entry.Key}: {error}";
                    return false;
                }
            }

            error = null;
            return true;
        }

        public void Release()
        {
            Ready = false;
            foreach (var navigation in spaces.Values)
            {
                if (navigation.Zone)
                {
                    navigation.Zone.Changed -= navigation.OnSpaceChanged;
                }

                navigation.Dispose();
            }

            spaces.Clear();
        }

        private void OnDestroy() => Release();
    }
}
