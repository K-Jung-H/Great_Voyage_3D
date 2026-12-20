using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace GreatVoyage.Items
{
    internal sealed class InventoryView
    {
        internal sealed class Cell
        {
            internal Inventory inventory;
            internal int slot;
            internal UnityEngine.UI.Image background;
            internal UnityEngine.UI.Text name;
            internal UnityEngine.UI.Text quantity;
            internal ItemStack displayed;
        }

        private static readonly Color Panel = new Color32(16, 33, 45, 255);
        private static readonly Color Normal = new Color32(36, 57, 71, 255);
        private static readonly Color Hover = new Color32(51, 84, 96, 255);
        private static readonly Color Selected = new Color32(18, 109, 106, 255);
        private static readonly Color Gold = new Color32(255, 211, 132, 255);
        private readonly List<Cell> cells = new();
        private readonly Font font;
        private readonly RectTransform root;
        private readonly RectTransform panel;
        private readonly RectTransform close;
        private readonly RectTransform title;
        private readonly RectTransform rule;
        private readonly UnityEngine.UI.Text controls;
        private readonly UnityEngine.UI.Text status;
        private readonly UnityEngine.UI.Text cursor;
        private readonly UnityEngine.UI.Text left;
        private readonly UnityEngine.UI.Text right;

        internal InventoryView(Transform parent)
        {
            font = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "Apple SD Gothic Neo",
                "Noto Sans CJK KR", "Arial" }, 20);
            root = new GameObject("Inventory", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster)).GetComponent<RectTransform>();
            root.SetParent(parent, false);
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1040, 640);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            var shade = Box(root, "Shade", 0, 0, 0, 0, new Color32(3, 12, 20, 205)).rectTransform;
            shade.anchorMin = Vector2.zero;
            shade.anchorMax = Vector2.one;
            panel = Box(root, "Ledger", 0, 0, 980, 548, Panel).rectTransform;
            title = Label(panel, -291, 227, 330, 40, "선내 물품 관리", 28, Gold).rectTransform;
            close = Label(panel, 365, 227, 180, 48, "닫기   [Esc]", 19, Color.white,
                TextAnchor.MiddleRight).rectTransform;
            rule = Box(panel, "Rule", 0, 192, 912, 2, Hover).rectTransform;
            left = Label(panel, 0, 157, 426, 36, "", 21, Gold);
            right = Label(panel, 236, 157, 426, 36, "", 21, Gold);
            status = Label(panel, 0, -181, 912, 36, "", 19, Gold, TextAnchor.MiddleCenter);
            controls = Label(panel, 0, -233, 930, 34, "",
                18, Color.white, TextAnchor.MiddleCenter);
            cursor = Label(root, 0, 0, 250, 36, "", 19, Gold);
            cursor.gameObject.AddComponent<UnityEngine.UI.Shadow>().effectDistance = new Vector2(1, -2);
        }

        private static RectTransform Rect(Transform parent, string name, float x, float y, float w, float h)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.sizeDelta = new Vector2(w, h);
            rect.anchoredPosition = new Vector2(x, y);
            return rect;
        }

        private static UnityEngine.UI.Image Box(Transform parent, string name, float x, float y,
            float w, float h, Color color)
        {
            var image = Rect(parent, name, x, y, w, h).gameObject.AddComponent<UnityEngine.UI.Image>();
            image.color = color;
            return image;
        }

        private UnityEngine.UI.Text Label(Transform parent, float x, float y, float w, float h, string value,
            int size, Color color, TextAnchor align = TextAnchor.MiddleLeft)
        {
            var text = Rect(parent, "Label", x, y, w, h).gameObject.AddComponent<UnityEngine.UI.Text>();
            text.font = font;
            text.fontSize = size;
            text.alignment = align;
            text.color = color;
            text.raycastTarget = false;
            text.text = value;
            return text;
        }

        private bool commanding;

        internal void Show(Inventory personal, Inventory storage, bool crew = false)
        {
            commanding = crew;
            title.GetComponent<UnityEngine.UI.Text>().text = crew ? "선원 운반 지시" : "선내 물품 관리";
            root.gameObject.SetActive(true);
            float width = storage == null ? 548 : 980;
            panel.sizeDelta = new Vector2(width, 548);
            title.anchoredPosition = new Vector2(199 - width / 2, 227);
            close.anchoredPosition = new Vector2(width / 2 - 125, 227);
            rule.sizeDelta = new Vector2(width - 68, 2);
            status.rectTransform.sizeDelta = new Vector2(width - 40, 36);
            controls.text = crew ? "좌클릭  한 스택     /     우클릭  절반     /     Esc  닫기" :
                "좌클릭  선택 · 이동     /     우클릭  절반 · 하나씩" +
                (storage == null ? "" : "     /     Shift + 클릭  빠른 이동");
            cursor.text = "";
            status.text = "";
            left.rectTransform.anchoredPosition = new Vector2(storage == null ? 0 : -236, 157);
            right.gameObject.SetActive(storage != null);
            int used = 0;
            Bind(personal, storage == null ? 0 : -236, ref used);
            if (storage != null)
            {
                Bind(storage, 236, ref used);
            }
            for (int i = used; i < cells.Count; i++)
            {
                cells[i].background.gameObject.SetActive(false);
            }
            Refresh(personal, storage);
        }

        private void Bind(Inventory inventory, float center, ref int used)
        {
            int rows = (inventory.Capacity + 3) / 4;
            float height = 294f / rows;
            for (int i = 0; i < inventory.Capacity; i++)
            {
                if (used == cells.Count)
                {
                    var bg = Box(panel, "Slot", 0, 0, 0, 0, Normal);
                    cells.Add(new Cell
                    {
                        background = bg,
                        name = Label(bg.transform, 0, 0, 88, 30, "", 19, Color.white),
                        quantity = Label(bg.transform, 0, 0, 88, 28, "", 18, Gold, TextAnchor.MiddleRight)
                    });
                }
                var cell = cells[used++];
                cell.inventory = inventory;
                cell.slot = i;
                var rect = cell.background.rectTransform;
                rect.gameObject.SetActive(true);
                rect.anchoredPosition = new Vector2(center + (i % 4 - 1.5f) * 110, 128 - (i / 4 + .5f) * height);
                rect.sizeDelta = new Vector2(103, height - 7);
                cell.name.rectTransform.anchoredPosition = Vector2.up * height * .17f;
                cell.quantity.rectTransform.anchoredPosition = Vector2.down * height * .18f;
            }
        }

        internal void Refresh(Inventory personal, Inventory storage)
        {
            left.text = (commanding ? "선원 소지품" : "소지품") + $"    {personal.Occupied} / {personal.Capacity}";
            if (storage != null)
            {
                right.text = $"보관 상자    {storage.Occupied} / {storage.Capacity}";
            }
            foreach (var cell in cells)
            {
                if (!cell.background.gameObject.activeSelf)
                    continue;
                var stack = cell.inventory[cell.slot];
                cell.displayed = stack;
                cell.background.color = Normal;
                cell.name.text = stack.IsEmpty ? "" : cell.inventory.Catalog[stack.ItemIndex].DisplayName;
                cell.quantity.text = stack.IsEmpty ? "" : stack.Count.ToString();
            }
        }

        internal Cell Hit(Vector2 point)
        {
            foreach (var cell in cells)
            {
                if (cell.background.gameObject.activeSelf &&
                    RectTransformUtility.RectangleContainsScreenPoint(cell.background.rectTransform, point))
                    return cell;
            }
            return null;
        }

        internal bool AtClose(Vector2 point) => RectTransformUtility.RectangleContainsScreenPoint(close, point);

        internal void Draw(Vector2 point, Cell hover, Cell selected, string held, string hint)
        {
            foreach (var cell in cells)
            {
                cell.background.color = cell == selected ? Selected : cell == hover ? Hover : Normal;
            }
            status.text = hint;
            cursor.text = held;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(root, point, null, out var local);
            cursor.rectTransform.anchoredPosition = local + new Vector2(140, -22);
        }

        internal void Hide()
        {
            if (root)
            {
                root.gameObject.SetActive(false);
            }
            foreach (var cell in cells)
            {
                cell.inventory = null;
            }
        }

        internal void Destroy()
        {
            if (font)
            {
                Object.Destroy(font);
            }
            if (root)
            {
                Object.Destroy(root.gameObject);
            }
        }
    }
}
