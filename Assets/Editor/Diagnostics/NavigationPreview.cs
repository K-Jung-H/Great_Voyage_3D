using System.Collections.Generic;
using GreatVoyage.Zones;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GreatVoyage.Navigation
{
    // Development visualization/input, separate from navigation and future crew movement.
    public sealed class NavigationPreview : MonoBehaviour
    {
        [SerializeField] private LocalNavigation navigation;
        [SerializeField] private ZoneSceneLoader zones;
        [SerializeField] private Text status;
        [SerializeField] private Material lineMaterial;
        private bool visible, hasStart, hasGoal;
        private Vector3 start, goal;
        private GameObject visuals;
        private Mesh wireMesh;
        private LineRenderer route;
        private readonly List<TextMesh> labels = new();
        private NavMeshPath path;
        private string result = "Choose start and goal";
        public void Configure(LocalNavigation nav, ZoneSceneLoader loader, Text text, Material material)
        { navigation = nav; zones = loader; status = text; lineMaterial = material; }
        private void OnEnable()
        {
            // NavMeshPath allocates native state and cannot be created in a MonoBehaviour initializer.
            path ??= new NavMeshPath();
            navigation.Rebuilt += OnRebuilt;
            if (navigation.Ready) OnRebuilt();
        }
        private void Update()
        {
            var keys = Keyboard.current;
            if (keys != null && keys.f6Key.wasPressedThisFrame) visible = !visible;
            bool active = visible && navigation.Ready && zones.CurrentZone == navigation.Zone;
            if (visuals) visuals.SetActive(active);
            if (status) status.text = !visible ? "F6: navigation preview" :
                $"Nav v{navigation.Version} {(navigation.Dirty ? "CHANGED - apply on edit exit" : "READY")} | 1: start / 2: goal at cursor\n{(navigation.LastError ?? result)}";
            if (!active || keys == null || Mouse.current == null) return;
            if (!(keys.digit1Key.wasPressedThisFrame || keys.digit2Key.wasPressedThisFrame)) return;
            if (EventSystem.current && EventSystem.current.IsPointerOverGameObject()) return;
            var ray = zones.PlayerInput.ViewCamera.ScreenPointToRay(Mouse.current.position.ReadValue());
            float nearest = float.PositiveInfinity; Vector3 point = default;
            foreach (var hit in Physics.RaycastAll(ray, zones.PlayerInput.ViewCamera.farClipPlane, 1 << 30, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider.GetComponentInParent<SimulationZone>() != navigation.Zone || hit.distance >= nearest) continue;
                nearest = hit.distance; point = navigation.Zone.transform.InverseTransformPoint(hit.point);
            }
            if (float.IsInfinity(nearest)) { result = "No floor in this Zone under cursor."; return; }
            if (keys.digit1Key.wasPressedThisFrame) { start = point; hasStart = true; }
            if (keys.digit2Key.wasPressedThisFrame) { goal = point; hasGoal = true; }
            DrawPath();
        }
        private void OnRebuilt()
        {
            if (!visuals)
            {
                if (wireMesh) Destroy(wireMesh);
                labels.Clear();
                visuals = new GameObject("Navigation Preview");
                visuals.transform.SetParent(navigation.Zone.transform, false);
                var filter = visuals.AddComponent<MeshFilter>();
                wireMesh = new Mesh { name = "Local navigation wireframe" };
                wireMesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                filter.sharedMesh = wireMesh;
                var renderer = visuals.AddComponent<MeshRenderer>(); renderer.sharedMaterial = lineMaterial;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var block = new MaterialPropertyBlock(); block.SetColor("_BaseColor", Color.cyan); renderer.SetPropertyBlock(block);
                var line = new GameObject("Path"); line.transform.SetParent(visuals.transform, false);
                route = line.AddComponent<LineRenderer>(); route.useWorldSpace = false;
                route.sharedMaterial = lineMaterial; route.widthMultiplier = .045f;
                route.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            // Only geometry sampled by this query type is displayed; no placement Cell visualization.
            var triangulation = NavMesh.CalculateTriangulation();
            var indices = new List<int>();
            var vertices = triangulation.vertices;
            for (int i = 0; i < triangulation.indices.Length; i += 3)
            {
                int a = triangulation.indices[i], b = triangulation.indices[i+1], c = triangulation.indices[i+2];
                Vector3 center = (vertices[a] + vertices[b] + vertices[c]) / 3;
                if (!NavMesh.SamplePosition(center, out _, .02f, navigation.Filter)) continue;
                indices.Add(a); indices.Add(b); indices.Add(b); indices.Add(c); indices.Add(c); indices.Add(a);
            }
            for (int i = 0; i < vertices.Length; i++) vertices[i] += Vector3.up * .035f;
            wireMesh.Clear(); wireMesh.vertices = vertices; wireMesh.SetIndices(indices, MeshTopology.Lines, 0); wireMesh.RecalculateBounds();
            DrawPath();
            visuals.SetActive(visible && zones.CurrentZone == navigation.Zone);
        }
        private void DrawPath()
        {
            if (!route) return;
            foreach (var label in labels) if (label) Destroy(label.gameObject);
            labels.Clear(); route.positionCount = 0;
            if (hasStart) AddLabel(start, "S", Color.green);
            if (hasGoal) AddLabel(goal, "G", Color.red);
            if (!hasStart || !hasGoal) return;
            if (!navigation.CalculatePath(start, goal, path, out var error)) { result = error; return; }
            result = path.status == NavMeshPathStatus.PathComplete ? "COMPLETE" : path.status == NavMeshPathStatus.PathPartial ? "PARTIAL - goal unreachable" : "NO PATH";
            var corners = path.corners;
            var color = path.status == NavMeshPathStatus.PathComplete ? Color.green : Color.yellow;
            var block = new MaterialPropertyBlock(); block.SetColor("_BaseColor", color); route.SetPropertyBlock(block);
            route.positionCount = corners.Length;
            for (int i = 0; i < corners.Length; i++)
            {
                route.SetPosition(i, corners[i] + Vector3.up * .075f);
                AddLabel(corners[i], (i+1).ToString(), color);
            }
            result += $" | {corners.Length} corners";
        }
        private void AddLabel(Vector3 point, string text, Color color)
        {
            var go = new GameObject("Waypoint " + text); go.transform.SetParent(visuals.transform, false);
            go.transform.localPosition = point + Vector3.up * .2f;
            var label = go.AddComponent<TextMesh>(); label.text = text; label.fontSize = 32;
            label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.GetComponent<MeshRenderer>().sharedMaterial = label.font.material;
            label.characterSize = .08f; label.anchor = TextAnchor.MiddleCenter; label.color = color;
            labels.Add(label);
        }
        private void LateUpdate()
        {
            if (!visible || !zones.PlayerInput) return;
            foreach (var label in labels) if (label) label.transform.rotation = zones.PlayerInput.ViewCamera.transform.rotation;
        }
        private void OnDisable()
        {
            if (navigation) navigation.Rebuilt -= OnRebuilt;
            if (visuals) Destroy(visuals);
            if (wireMesh) Destroy(wireMesh);
            labels.Clear();
        }
    }
}
