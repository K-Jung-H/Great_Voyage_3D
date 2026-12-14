using System;
using System.Collections.Generic;
using GreatVoyage.Movement;
using GreatVoyage.Zones;
using UnityEngine;

namespace GreatVoyage.Grid
{
    internal sealed class FurnitureObjects
    {
        internal readonly struct Pose
        {
            private readonly Transform parent;
            private readonly Vector3 position, scale;
            private readonly Quaternion rotation;
            private readonly bool active;
            private readonly Transform[] children;
            private readonly int[] layers;
            private readonly Renderer[] renderers;
            private readonly bool[] visibility;
            public Pose(FurniturePlacement item)
            {
                parent = item.transform.parent;
                position = item.transform.localPosition;
                rotation = item.transform.localRotation;
                scale = item.transform.localScale;
                active = item.gameObject.activeSelf;
                children = item.GetComponentsInChildren<Transform>(true);
                layers = new int[children.Length];
                renderers = item.GetComponentsInChildren<Renderer>(true);
                visibility = new bool[renderers.Length];
                for (int i = 0; i < renderers.Length; i++) visibility[i] = renderers[i].forceRenderingOff;
                for (int i = 0; i < children.Length; i++) layers[i] = children[i].gameObject.layer;
            }
            public void Restore(FurniturePlacement item)
            {
                item.transform.SetParent(parent, false);
                item.transform.SetLocalPositionAndRotation(position, rotation);
                item.transform.localScale = scale;
                for (int i = 0; i < children.Length; i++)
                    if (children[i]) children[i].gameObject.layer = layers[i];
                for (int i = 0; i < renderers.Length; i++)
                    if (renderers[i]) renderers[i].forceRenderingOff = visibility[i];
                item.gameObject.SetActive(active);
            }
        }

        private readonly Dictionary<string, FurniturePlacement> items = new(StringComparer.Ordinal);
        private readonly Dictionary<string, Renderer[]> renderers = new(StringComparer.Ordinal);
        private readonly Dictionary<Renderer, bool> originalVisibility = new();
        private readonly Dictionary<Renderer, SimulationZone> visibilitySources = new();
        private readonly Dictionary<string, Collider[]> colliders = new(StringComparer.Ordinal);
        private readonly Dictionary<string, Bounds?> lastBounds = new(StringComparer.Ordinal);
        private readonly Dictionary<SimulationZone, Action<bool>> subscriptions = new();
        public IEnumerable<FurniturePlacement> Items => items.Values;
        public bool TryGet(string id, out FurniturePlacement item)
        {
            item = null;
            return id != null && items.TryGetValue(id, out item);
        }
        public static GameObject CreateStaging()
        {
            var staging = new GameObject("Furniture staging");
            staging.SetActive(false);
            return staging;
        }
        public static FurniturePlacement PrepareCreate(FurnitureDefinition definition, Transform staging)
        {
            var go = UnityEngine.Object.Instantiate(definition.Prefab, staging);
            go.SetActive(false);
            var item = go.GetComponent<FurniturePlacement>();
            return item ? item : go.AddComponent<FurniturePlacement>();
        }
        private void RefreshVisibility(SimulationZone zone)
        {
            foreach (var pair in items)
                if (pair.Value && pair.Value.Zone == zone && renderers.TryGetValue(pair.Key, out var list))
                    foreach (var renderer in list)
                        if (renderer) renderer.forceRenderingOff = originalVisibility[renderer] || !zone.IsVisible;
        }
        public Bounds? CaptureBounds(string id, Transform carrier, bool refresh = true)
        {
            if (!refresh) return lastBounds.TryGetValue(id, out var cached) ? cached : null;
            Bounds? result = null;
            if (colliders.TryGetValue(id, out var list))
                foreach (var collider in list)
                {
                    if (!collider || !collider.enabled || !collider.gameObject.activeInHierarchy)
                    { lastBounds[id] = null; return null; }
                    var bounds = collider.bounds;
                    if (bounds.size == Vector3.zero) { lastBounds[id] = null; return null; }
                    for (int i = 0; i < 8; i++)
                    {
                        var point = carrier.InverseTransformPoint(bounds.center + Vector3.Scale(bounds.extents,
                            new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1)));
                        if (result.HasValue) { var value = result.Value; value.Encapsulate(point); result = value; }
                        else result = new Bounds(point, Vector3.zero);
                    }
                }
            lastBounds[id] = result;
            return result;
        }
        public static void ApplyPose(ShipCellGrid grid, FurniturePlacement item,
            FurnitureState.Entry entry, FurnitureDefinition definition, SimulationZone zone)
        {
            var rotation = Quaternion.Euler(0, entry.Turns * 90, 0);
            var position = grid.CellLocalCenter(entry.Anchor) - rotation * definition.Pivot * grid.CellSize;
            item.transform.SetParent(zone.transform, false);
            item.transform.SetLocalPositionAndRotation(position - zone.LocalOrigin, rotation);
            item.transform.localScale = Vector3.one * grid.CellSize;
        }
        public void Bind(ShipCellGrid grid, FurniturePlacement item, FurnitureState.Entry entry,
            FurnitureDefinition definition, SimulationZone zone)
        {
            if (items.TryGetValue(entry.InstanceId, out var existing) && existing != item)
                throw new InvalidOperationException("Duplicate furniture object: " + entry.InstanceId);
            ApplyPose(grid, item, entry, definition, zone);
            foreach (var child in item.GetComponentsInChildren<Transform>(true))
                child.gameObject.layer = PlanarActor.EquipmentLayer;
            item.Bind(grid, entry, definition, zone);
            items[entry.InstanceId] = item;
            if (!renderers.ContainsKey(entry.InstanceId))
            {
                var list = item.GetComponentsInChildren<Renderer>(true);
                renderers.Add(entry.InstanceId, list);
                foreach (var renderer in list)
                    if (!originalVisibility.ContainsKey(renderer))
                    {
                        bool transferred = zone.TryTakeContentVisibility(renderer, out var original);
                        originalVisibility.Add(renderer, transferred ? original : renderer.forceRenderingOff);
                        if (transferred) visibilitySources.Add(renderer, zone);
                    }
                colliders.Add(entry.InstanceId, item.GetComponentsInChildren<Collider>(true));
            }
            if (!subscriptions.ContainsKey(zone))
            {
                Action<bool> handler = _ => RefreshVisibility(zone);
                subscriptions.Add(zone, handler);
                zone.VisibilityChanged += handler;
            }
            RefreshVisibility(zone);
        }
        public void Unbind(string id)
        {
            if (!TryGet(id, out var item)) return;
            items.Remove(id);
            if (renderers.TryGetValue(id, out var list))
                foreach (var renderer in list)
                {
                    if (renderer)
                        renderer.forceRenderingOff = originalVisibility[renderer];
                    // Unity's destroyed-object null comparison must not skip managed-key removal.
                    originalVisibility.Remove(renderer);
                    if (visibilitySources.Remove(renderer, out var source) && source)
                        source.ReturnContentVisibility(renderer);
                }
            renderers.Remove(id);
            colliders.Remove(id);
            lastBounds.Remove(id);
            if (item) item.Unbind();
        }
        public void Release()
        {
            foreach (var subscription in subscriptions)
                if (subscription.Key) subscription.Key.VisibilityChanged -= subscription.Value;
            subscriptions.Clear();
            foreach (var id in new List<string>(items.Keys)) Unbind(id);
            originalVisibility.Clear();
            visibilitySources.Clear();
            renderers.Clear();
            colliders.Clear();
            lastBounds.Clear();
        }
        public static void DestroyOwned(GameObject go)
        {
            if (!go) return;
            go.SetActive(false);
            if (Application.isPlaying) UnityEngine.Object.Destroy(go);
            else UnityEngine.Object.DestroyImmediate(go);
        }
    }
}
