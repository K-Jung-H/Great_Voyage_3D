using System.Collections.Generic;
using GreatVoyage.Zones;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace GreatVoyage.Grid
{
    internal enum StorageViewMode
    {
        Ship,
        List,
        Combined
    }

    internal sealed class StorageManagement
    {
        private readonly ZoneSceneLoader zones;
        private readonly ShipCellGrid grid;
        private readonly FurnitureSelection selection;
        private readonly List<StorageStateMachine> boxes = new();
        private readonly List<Text> lines = new();
        private readonly RectTransform root;
        private readonly Font font;
        private readonly Text[] tabs = new Text[3];
        private readonly Text floor, close, list, note;
        private readonly Color normal = new Color32(23, 49, 65, 247);
        private readonly Color active = new Color32(12, 114, 106, 255);
        private System.IDisposable pause;
        private StorageViewMode mode = StorageViewMode.Combined;
        private SimulationZone zone;
        private readonly PlayerInteractionView interaction;
        private StorageStateMachine armed;
        private StorageStateMachine selected;
        private Vector3 focus;
        private float distance = 16;
        private int scroll;
        private Vector2 size;
        internal bool IsOpen => pause != null;

        internal StorageManagement(ZoneSceneLoader zones, ShipCellGrid grid, PlayerInteractionView interaction)
        {
            this.interaction = interaction;
            this.zones = zones;
            this.grid = grid;
            selection = Object.FindAnyObjectByType<ShipPlacementMode>().Selection;
            font = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "Arial" }, 18);
            root = new GameObject("Storage Management", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster)).GetComponent<RectTransform>();
            root.SetParent(zones.transform, false);
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 95;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1040, 640);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            list = Label("");
            tabs[0] = Label("선박");
            tabs[1] = Label("목록");
            tabs[2] = Label("통합");
            floor = Label("");
            close = Label("닫기  Esc");
            note = Label("");
            root.gameObject.SetActive(false);
        }

        private Text Label(string value)
        {
            var bg = new GameObject("Button", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            bg.transform.SetParent(root, false);
            bg.GetComponent<UnityEngine.UI.Image>().color = normal;
            var label = new GameObject("Text", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            label.transform.SetParent(bg.transform, false);
            label.rectTransform.anchorMin = Vector2.zero;
            label.rectTransform.anchorMax = Vector2.one;
            label.rectTransform.sizeDelta = Vector2.zero;
            label.font = font;
            label.fontSize = 17;
            label.resizeTextForBestFit = true;
            label.resizeTextMaxSize = 17;
            label.resizeTextMinSize = 10;
            label.supportRichText = false;
            label.alignment = TextAnchor.MiddleCenter;
            label.text = value;
            return label;
        }

        private static void Place(Text text, float x, float y, float w, float h)
        {
            var rect = (RectTransform)text.transform.parent;
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(w, h);
        }

        private static bool Hit(Text text, Vector2 point)
        {
            return text.transform.parent.gameObject.activeInHierarchy &&
                RectTransformUtility.RectangleContainsScreenPoint((RectTransform)text.transform.parent, point);
        }

        internal void Open()
        {
            boxes.Clear();
            foreach (var item in grid.Furniture)
                if (item.Machine is StorageStateMachine storage)
                    boxes.Add(storage);
            boxes.Sort((a, b) => a.Number.CompareTo(b.Number));
            pause = GameTime.Pause(PauseType.ManagementUI);
            zone = zones.CurrentZone;
            focus = zone.transform.InverseTransformPoint(zones.Player.position);
            selected = null;
            Show();
        }

        internal void Show()
        {
            root.gameObject.SetActive(true);
            Canvas.ForceUpdateCanvases();
            Layout();
        }

        private int Rows => Mathf.Max(1, (int)((size.y - 150) / 50));

        private void Layout()
        {
            size = root.rect.size;
            float x = size.x / 2, y = size.y / 2;
            for (int i = 0; i < tabs.Length; i++)
            {
                Place(tabs[i], 82 + i * 122 - x, y - 45, 116, 46);
                tabs[i].transform.parent.GetComponent<UnityEngine.UI.Image>().color = i == (int)mode ? active : normal;
            }
            Place(close, x - 83, y - 45, 126, 46);
            Place(floor, x - 260, y - 45, 212, 46);
            floor.transform.parent.gameObject.SetActive(mode != StorageViewMode.List);
            floor.text = zone.Id + "   다음 층  ›";
            Place(note, 0, 32 - y, 780, 38);
            note.text = boxes.Count == 0 ? "배치된 보관 상자가 없습니다" :
                mode == StorageViewMode.List ? "상자를 선택하세요     /     휠  목록 이동" :
                "상자 클릭     /     우클릭 드래그  시점 이동     /     휠  확대·축소";
            float width = mode == StorageViewMode.List ? size.x - 40 : 336;
            list.transform.parent.gameObject.SetActive(mode != StorageViewMode.Ship);
            Place(list, 20 + width / 2 - x, -10, width, size.y - 136);
            scroll = Mathf.Clamp(scroll, 0, Mathf.Max(0, boxes.Count - Rows));
            while (lines.Count < Rows)
                lines.Add(Label(""));
            for (int i = 0; i < lines.Count; i++)
            {
                var line = lines[i];
                bool show = mode != StorageViewMode.Ship && i < Rows && i + scroll < boxes.Count;
                line.transform.parent.gameObject.SetActive(show);
                if (!show)
                    continue;
                var box = boxes[i + scroll];
                var stock = box.Item.Storage;
                line.text = $"{box.Label}     {box.Item.Zone.Id}     {stock.Occupied}/{stock.Capacity}" +
                    (!box.Usable ? "  사용 불가" : box.Locked ? "  잠금" : "");
                line.transform.parent.GetComponent<UnityEngine.UI.Image>().color = selected == box ? active : new Color32(38, 68, 83, 255);
                Place(line, 20 + width / 2 - x, y - 108 - 50 * i, width - 12, 45);
            }
        }

        private void ChangeFloor(SimulationZone next)
        {
            interaction.Hide();
            armed = null;
            zone = next;
            foreach (var space in zones.Ship.Zones)
                space.SetVisible(space == zone);
            Layout();
        }

        private void CycleFloor()
        {
            var spaces = zones.Ship.Zones;
            for (int i = 0; i < spaces.Count; i++)
            {
                if (spaces[i] != zone)
                    continue;
                focus = spaces[(i + 1) % spaces.Count].LocalBounds.center;
                ChangeFloor(spaces[(i + 1) % spaces.Count]);
                return;
            }
        }

        private FurniturePlacement Choose(StorageStateMachine box)
        {
            if (box == null || !box.Usable)
                return null;
            selected = box;
            focus = box.Item.Zone.transform.InverseTransformPoint(box.Item.transform.position);
            ChangeFloor(box.Item.Zone);
            selection.Select(box.Item);
            root.gameObject.SetActive(false);
            return box.Item;
        }

        internal void Aim()
        {
            if (mode == StorageViewMode.List)
                return;
            var camera = zones.PlayerInput.ViewCamera;
            var rotation = zone.transform.rotation * Quaternion.Euler(67, 0, 0);
            var center = zone.transform.TransformPoint(focus);
            if (mode == StorageViewMode.Combined)
                center -= rotation * Vector3.right * (distance * .26f);
            camera.transform.SetPositionAndRotation(center - rotation * Vector3.forward * distance, rotation);
        }

        internal bool Continue(out FurniturePlacement target)
        {
            target = null;
            if (Keyboard.current?.escapeKey.wasPressedThisFrame == true)
                return false;
            if (size != root.rect.size)
                Layout();
            Aim();
            var mouse = Mouse.current;
            if (mouse == null)
                return true;
            var point = mouse.position.ReadValue();
            bool click = mouse.leftButton.wasPressedThisFrame;
            if (click && Hit(close, point))
                return false;
            for (int i = 0; i < tabs.Length; i++)
            {
                if (!click || !Hit(tabs[i], point))
                    continue;
                interaction.Hide();
                mode = (StorageViewMode)i;
                Layout();
                return true;
            }
            if (click && Hit(floor, point))
            {
                CycleFloor();
                return true;
            }
            float wheel = mouse.scroll.ReadValue().y;
            if (Hit(list, point) || Hit(close, point) || Hit(floor, point) || Hit(note, point) ||
                Hit(tabs[0], point) || Hit(tabs[1], point) || Hit(tabs[2], point))
            {
                Preview(null);
                if (wheel != 0)
                {
                    scroll -= (int)Mathf.Sign(wheel);
                    Layout();
                }
                if (click)
                    for (int i = 0; i < lines.Count; i++)
                        if (Hit(lines[i], point))
                        {
                            target = Choose(boxes[i + scroll]);
                            break;
                        }
                return true;
            }
            if (mode == StorageViewMode.List)
                return true;
            if (mouse.rightButton.isPressed)
            {
                var delta = mouse.delta.ReadValue() * (distance / Screen.height);
                focus -= new Vector3(delta.x, 0, delta.y);
            }
            if (wheel != 0)
                distance = Mathf.Clamp(distance - Mathf.Sign(wheel) * 2, 5, 60);
            var camera = zones.PlayerInput.ViewCamera;
            var item = selection.Pick(camera.ScreenPointToRay(point), camera.farClipPlane, zone, grid);
            var hovered = item ? item.Machine as StorageStateMachine : null;
            if (click)
            {
                if (hovered != null && armed == hovered && hovered.Usable)
                {
                    target = Choose(hovered);
                    return true;
                }
                armed = selected = hovered;
                selection.Select(hovered?.Item);
                Layout();
            }
            Preview(hovered);
            return true;
        }

        private void Preview(StorageStateMachine hovered)
        {
            var box = hovered ?? (selected != null && selected.Item.Zone == zone ? selected : null);
            if (mode == StorageViewMode.List || box == null || !box.Item)
            {
                interaction.Hide();
                if (mode != StorageViewMode.List && boxes.Count > 0)
                    note.text = "상자 클릭     /     우클릭 드래그  시점 이동     /     휠  확대·축소";
                return;
            }
            interaction.Highlight(zones.PlayerInput.ViewCamera, box.Item);
            var stock = box.Item.Storage;
            string action = !box.Usable ? "사용 불가" : armed == box ? "다시 클릭해 열기" : "클릭해 선택";
            note.text = $"{box.Label}    {zone.Id}    {stock.Occupied}/{stock.Capacity}칸    " +
                $"{(box.Locked ? "선원 잠금" : "선원 허용")}    {action}";
        }

        internal void Close()
        {
            if (!IsOpen)
                return;
            root.gameObject.SetActive(false);
            if (zones && zones.Ship)
                foreach (var space in zones.Ship.Zones)
                    space.SetVisible(space == zones.CurrentZone);
            if (interaction)
                interaction.Hide();
            armed = null;
            if (selection)
                selection.Select(null);
            boxes.Clear();
            selected = null;
            pause.Dispose();
            pause = null;
        }

        internal void Destroy()
        {
            Close();
            Object.Destroy(root.gameObject);
            Object.Destroy(font);
        }
    }
}
