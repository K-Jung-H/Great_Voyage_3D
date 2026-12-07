using System.Collections.Generic;
using GreatVoyage.Movement;
using GreatVoyage.Zones;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GreatVoyage.Grid
{
    public sealed class ShipPlacementMode : MonoBehaviour
    {
        [SerializeField] private ShipCellGrid grid;
        [SerializeField] private FurnitureDefinition furniture;
        [SerializeField] private FurnitureSelection selection;
        [SerializeField] private GreatVoyage.Navigation.LocalNavigation navigation;
        private string exitError;
        public FurnitureSelection Selection => selection;
        private FurnitureDefinition previewDefinition;
        private readonly List<Vector3Int> candidateCells = new();
        [SerializeField] private ZoneSceneLoader zones;
        [SerializeField] private MeshFilter overlay;
        [SerializeField] private Transform preview;
        [SerializeField] private Button toggle;
        [SerializeField] private Text status;
        private Mesh mesh;

        private bool editing;
        private System.IDisposable pause;
        private int slice;
        private GameObject moving;
        private int turns;
        private MaterialPropertyBlock tint;

        public bool IsEditing => editing;
        public void Configure(ShipCellGrid g,ZoneSceneLoader z,MeshFilter o,Transform v,Button b,Text text)
        { grid=g; zones=z; overlay=o; preview=v; toggle=b; status=text; }
        private void OnEnable()
        {
            tint ??= new MaterialPropertyBlock();
            toggle.onClick.AddListener(Toggle);
            zones.EnvironmentReleased+=ResetInteraction;
            grid.FurnitureReset+=ResetInteraction;
            grid.FurnitureRemoved+=OnFurnitureRemoved;
            zones.CurrentZoneChanged+=ZoneChanged;
            overlay.gameObject.SetActive(false); preview.gameObject.SetActive(false);
        }
        private void ResetInteraction() { Close(); if (selection) selection.Select(null); }
        private void OnFurnitureRemoved(FurniturePlacement item)
        {
            if (selection.Selected == item) selection.Select(null);
            if (moving == item.gameObject) { moving = null; if (preview) preview.gameObject.SetActive(false); }
        }
        private void ZoneChanged(SimulationZone zone)
        {
            ResetInteraction();
            foreach (var item in grid.Furniture)
                foreach (var renderer in item.GetComponentsInChildren<Renderer>()) renderer.forceRenderingOff = item.Zone != zone;
        }
        public void Toggle() { if(editing) Exit(); else Enter(); }
        private void Enter()
        {
            if(editing || !furniture || !furniture.Prefab || !zones.Ready || zones.PlayerInput.TransitionInProgress) return;
            pause = GameTime.Pause();
            try
            {
                // Freeze and query the same final carrier/Zone pose, including UI-driven entry.
                zones.CurrentZone.Follow(grid.transform);
                Physics.SyncTransforms();
                editing=true; moving=null; turns=0;
                BuildFurnitureMesh();
                // View the placement level under the player, in the common ship coordinates.
                slice=grid.WorldToCell(zones.Player.position+grid.transform.up*.05f).y;
                var vertices=new List<Vector3>(); var indices=new List<int>();
                foreach(var cell in grid.Cells)
                {
                    if(cell.index.y!=slice || !zones.CurrentZone.Contains(grid.CellWorldCenter(cell.index))) continue;
                    Vector3 min=grid.LocalOrigin+(Vector3)cell.index*grid.CellSize+Vector3.up*.025f;
                    int start=vertices.Count; float s=grid.CellSize;
                    vertices.Add(min); vertices.Add(min+Vector3.right*s);
                    vertices.Add(min+new Vector3(s,0,s)); vertices.Add(min+Vector3.forward*s);
                    for(int i=0;i<4;i++) { indices.Add(start+i); indices.Add(start+(i+1)%4); }
                }
                if(!mesh) { mesh=new Mesh { name="Placement Cell Overlay" }; mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32; }
                mesh.Clear(); mesh.SetVertices(vertices); mesh.SetIndices(indices,MeshTopology.Lines,0); mesh.RecalculateBounds();
                overlay.sharedMesh=mesh; overlay.gameObject.SetActive(true);
            }
            catch
            {
                Close();
                throw;
            }
        }
        public void Exit()
        {
            if (editing && navigation && !navigation.TryRefresh(out exitError)) return;
            Close();
        }
        private void Close()
        {
            exitError = null;
            pause?.Dispose();
            pause = null;
            editing=false; moving=null; turns=0;
            if(overlay) overlay.gameObject.SetActive(false);
            if(preview) preview.gameObject.SetActive(false);
        }
        private void Update()
        {
            toggle.interactable=zones.Ready;
            if(Keyboard.current!=null)
            {
                if(Keyboard.current.tabKey.wasPressedThisFrame) Toggle();
                if(editing && Keyboard.current.escapeKey.wasPressedThisFrame) Exit();
                if(editing && Keyboard.current.qKey.wasPressedThisFrame) CycleFurniture(-1);
                if(editing && Keyboard.current.eKey.wasPressedThisFrame) CycleFurniture(1);
            }
            status.text=editing ? $"Q/E: furniture [{furniture.FurnitureId}]   Click: place / pick up   R: rotate   Delete: remove   Esc: exit" : "Tab or button: enter ship edit";
            if (exitError != null) status.text = "Navigation update failed; editing remains paused: " + exitError;
            if (!zones.Ready || Mouse.current == null) return;
            if (!editing)
            {
                if (!zones.PlayerInput.TransitionLocked && Mouse.current.leftButton.wasPressedThisFrame &&
                    !(EventSystem.current && EventSystem.current.IsPointerOverGameObject()))
                {
                    var selectionRay = zones.PlayerInput.ViewCamera.ScreenPointToRay(Mouse.current.position.ReadValue());
                    selection.Select(selection.Pick(selectionRay, zones.PlayerInput.ViewCamera.farClipPlane, zones.CurrentZone, grid));
                }
                return;
            }
            preview.gameObject.SetActive(false);
            if(EventSystem.current && EventSystem.current.IsPointerOverGameObject()) return;
            var ray=zones.PlayerInput.ViewCamera.ScreenPointToRay(Mouse.current.position.ReadValue());
            var keyboard = Keyboard.current;
            var mouse = Mouse.current;
            if (keyboard != null && keyboard.rKey.wasPressedThisFrame) turns = (turns + 1) % 4;
            var picked = selection.Pick(ray, zones.PlayerInput.ViewCamera.farClipPlane, zones.CurrentZone, grid);
            var hovered = picked ? picked.gameObject : null;
            if (hovered && !moving)
            {
                if (keyboard != null && keyboard.deleteKey.wasPressedThisFrame)
                {
                    ClearFootprint(hovered);

                    hovered.SetActive(false);
                    Destroy(hovered);
                    return;
                }
                if (mouse.leftButton.wasPressedThisFrame)
                {
                    selection.Select(picked);
                    moving = hovered;
                    turns = moving.GetComponent<FurniturePlacement>().Turns;
                    furniture = moving.GetComponent<FurniturePlacement>().Definition;
                    BuildFurnitureMesh();
                }
                return;
            }
            var plane = new Plane(grid.transform.up, grid.transform.TransformPoint(grid.LocalOrigin + Vector3.up * (slice * grid.CellSize + .025f)));
            if (!plane.Raycast(ray, out float distance)) return;
            var cell = grid.WorldToCell(ray.GetPoint(distance)); cell.y = slice;
            var rotation = Quaternion.Euler(0, turns * 90, 0);
            furniture.GetOccupiedCells(cell, turns, candidateCells);
            var center = grid.CellLocalCenter(cell);
            var scale = Vector3.one * grid.CellSize;
            preview.SetLocalPositionAndRotation(center - rotation * furniture.Pivot * grid.CellSize, rotation);
            preview.localScale = scale;
            preview.gameObject.SetActive(true);
            bool valid = candidateCells.Count > 0;
            foreach (var occupiedCell in candidateCells) valid &= Available(occupiedCell);
            string reason = valid ? null : "Outside placement area or cells occupied";
            tint.SetColor("_BaseColor", valid ? Color.green : Color.red);
            foreach (var renderer in preview.GetComponentsInChildren<Renderer>()) renderer.SetPropertyBlock(tint);
            if (!valid) status.text = reason;
            if (!valid || !mouse.leftButton.wasPressedThisFrame) return;
            var item = moving;
            if (!item)
            {
                item = Instantiate(furniture.Prefab);
                item.name = furniture.FurnitureId;
                item.layer = PlanarActor.EquipmentLayer;
                item.transform.SetParent(zones.CurrentZone.transform, false);
                foreach (var child in item.GetComponentsInChildren<Transform>(true)) child.gameObject.layer = PlanarActor.EquipmentLayer;
            }
            var placement = item.GetComponent<FurniturePlacement>();
            if (!placement) placement = item.AddComponent<FurniturePlacement>();
            if (!moving) placement.RestoreIdentity(System.Guid.NewGuid().ToString("N"));
            if (!grid.TryPlace(placement, furniture, cell, turns, zones.CurrentZone))
            {
                if (!moving) Destroy(item);
                return;
            }
            selection.Select(placement);
            moving = null;
            Physics.SyncTransforms();
        }

        private void CycleFurniture(int direction)
        {
            var catalog = grid.Catalog;
            if (!catalog || catalog.Count == 0) return;
            int current = -1;
            for (int i = 0; i < catalog.Count; i++) if (catalog[i] == furniture) { current = i; break; }
            for (int step = 1; step <= catalog.Count; step++)
            {
                int index = ((current + direction * step) % catalog.Count + catalog.Count) % catalog.Count;
                var next = catalog[index];
                if (!next || !next.Prefab) continue;
                // A pending move has not changed its original pose or occupancy.
                moving = null;
                turns = 0;
                furniture = next;
                BuildFurnitureMesh();
                return;
            }
        }
        private void BuildFurnitureMesh()
        {
            if (previewDefinition == furniture && preview) return;
            previewDefinition = furniture;
                        var oldPreview = preview;
            preview = Instantiate(furniture.Prefab, grid.transform).transform;
            preview.name = "Furniture Placement Preview";
            preview.gameObject.SetActive(false);
            foreach (var collider in preview.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
            foreach (var body in preview.GetComponentsInChildren<Rigidbody>(true)) { body.isKinematic = true; body.detectCollisions = false; }
            oldPreview.gameObject.SetActive(false);
            Destroy(oldPreview.gameObject);
        }
        private bool Available(Vector3Int cell) =>
            grid.CanOccupyInZone(cell, zones.CurrentZone, moving ? moving.GetComponent<FurniturePlacement>() : null);

        private void ClearFootprint(GameObject item)
        {
            grid.RemoveFurniture(item.GetComponent<FurniturePlacement>());
        }
        private void OnDisable()
        {
            ResetInteraction();
            grid.FurnitureReset-=ResetInteraction;
            grid.FurnitureRemoved-=OnFurnitureRemoved;
            if(toggle) toggle.onClick.RemoveListener(Toggle);
            if(zones) { zones.EnvironmentReleased-=ResetInteraction; zones.CurrentZoneChanged-=ZoneChanged; }
        }
        private void OnDestroy()
        {
            if (mesh) Destroy(mesh);

        }
    }
}
















