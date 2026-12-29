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
            foodTitle = Label(panel, 0, 157, 260, 36, "", 20, Gold);
            divider = Box(panel, "Divider", 0, -1, 2, 338, Hover).rectTransform;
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
            text.supportRichText = false;
            text.text = value;
            return text;
        }

        private bool commanding;
        private Grid.StorageStateMachine policy;
        private InputField nameInput;
        private readonly List<UnityEngine.UI.Text> toggles = new();
        private int firstToggle;
        private int inspectedSlot = -1;
        private string recommendation;
        private readonly UnityEngine.UI.Text foodTitle;
        private readonly RectTransform divider;
        private Inventory bag, box, food;
        private int bagRow, boxRow, foodRow;
        private float width;
        internal bool Naming => nameInput && nameInput.isFocused;

        private void BuildHeader()
        {
            var bg = Box(panel, "Name", -292, 227, 200, 38, Normal);
            var text = Label(bg.transform, 0, 0, 188, 34, "", 18, Color.white);
            text.supportRichText = false;
            nameInput = bg.gameObject.AddComponent<InputField>();
            nameInput.textComponent = text;
            nameInput.targetGraphic = bg;
            nameInput.characterLimit = 16;
            nameInput.onEndEdit.AddListener(value =>
            {
                if (policy == null)
                    return;
                policy.Rename(value);
                nameInput.SetTextWithoutNotify(policy.Name);
            });
            for (int i = 0; i <= Grid.StorageStateMachine.Types.Length; i++)
            {
                var button = Box(panel, "Policy", -140 + 73 * i, 227, 69, 38, Normal);
                toggles.Add(Label(button.transform, 0, 0, 68, 34, "", 16, Color.white, TextAnchor.MiddleCenter));
            }
        }

        private void Header()
        {
            inspectedSlot = -1;
            for (int i = 0; i < toggles.Count; i++)
            {
                var label = toggles[i];
                var rect = (RectTransform)label.transform.parent;
                bool visible = policy != null && (i == 0 || i > firstToggle && i <= firstToggle + 6);
                rect.gameObject.SetActive(visible);
                if (!visible)
                    continue;
                rect.anchoredPosition = new Vector2(-140 + 73 * (i == 0 ? 0 : i - firstToggle), 227);
                var type = i == 0 ? StorageType.None : Grid.StorageStateMachine.Types[i - 1];
                bool on = i == 0 ? !policy.Locked : policy.Allows(type);
                label.text = type switch
                {
                    StorageType.None => on ? "열림" : "잠금",
                    StorageType.Fish => "물고기",
                    StorageType.Food => "음식",
                    StorageType.Ingredient => "재료",
                    StorageType.TradeGoods => "무역품",
                    StorageType.Equipment => "장비",
                    StorageType.Tool => "도구",
                    _ => type.ToString()
                };
                rect.GetComponent<UnityEngine.UI.Image>().color = on ? Selected : Normal;
                label.color = on ? Color.white : Gold;
            }
        }

        internal bool HandleHeader(Vector2 point, bool click, float wheel)
        {
            if (policy == null)
                return false;
            if (RectTransformUtility.RectangleContainsScreenPoint(nameInput.GetComponent<RectTransform>(), point))
                return true;
            for (int i = 0; i < toggles.Count; i++)
            {
                var rect = (RectTransform)toggles[i].transform.parent;
                if (!rect.gameObject.activeSelf || !RectTransformUtility.RectangleContainsScreenPoint(rect, point))
                    continue;
                if (click)
                {
                    if (i == 0)
                        policy.ToggleLock();
                    else
                        policy.Toggle(Grid.StorageStateMachine.Types[i - 1]);
                }
                if (wheel != 0)
                    firstToggle = Mathf.Clamp(firstToggle - (int)Mathf.Sign(wheel), 0, Mathf.Max(0, toggles.Count - 7));
                if (click || wheel != 0)
                    Header();
                return true;
            }
            return false;
        }

        internal void Show(Inventory personal, Inventory storage, bool crew, Grid.StorageStateMachine settings, Inventory meals)
        {
            commanding = crew;
            policy = crew ? null : settings;
            bag = personal;
            box = storage;
            food = meals;
            firstToggle = bagRow = boxRow = foodRow = 0;
            root.gameObject.SetActive(true);
            if (!nameInput)
                BuildHeader();
            nameInput.gameObject.SetActive(policy != null);
            if (policy != null)
                nameInput.SetTextWithoutNotify(policy.Name);
            Header();
            title.GetComponent<UnityEngine.UI.Text>().text = policy != null ? $"#{policy.Number:000}" :
                crew ? "선원 운반 지시" : food != null ? "화덕 재고" : "선내 물품 관리";
            title.sizeDelta = new Vector2(policy == null ? 330 : 74, 40);
            title.GetComponent<UnityEngine.UI.Text>().fontSize = policy == null ? 28 : 20;
            controls.text = crew ? "좌클릭  한 스택     /     우클릭  절반     /     Esc  닫기" :
                "좌클릭  이동    /    우클릭  절반 · 하나씩    /    휠  스크롤" +
                (storage == null || personal == null ? "" : "    /    Shift + 클릭  빠른 이동");
            cursor.text = status.text = "";
            Layout();
        }

        private float StorageWidth => bag == null ? width - 60 : (width - 60) * .6f;

        private static string Range(Inventory inventory, int row, float span)
        {
            int columns = Mathf.Max(1, Mathf.FloorToInt(span / 90));
            int rows = (inventory.Capacity + columns - 1) / columns;
            return rows <= 3 ? "" : $"   ·   {row + 1}–{row + 3}/{rows}행";
        }

        internal bool Scroll(Vector2 point, float wheel)
        {
            if (width != Width)
            {
                Layout();
                return true;
            }
            if (wheel == 0)
                return false;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(panel, point, null, out var local);
            if (local.y < -166 || local.y > 176 || Mathf.Abs(local.x) > (width - 60) / 2)
                return false;
            float x = local.x + (width - 60) / 2;
            int step = (int)Mathf.Sign(wheel);
            if (box == null || x >= StorageWidth)
                bagRow -= step;
            else if (food != null && x >= StorageWidth / 2)
                foodRow -= step;
            else
                boxRow -= step;
            Layout();
            return true;
        }

        private float Width => box == null ? 548 : Mathf.Clamp(root.rect.width - 60, 980, 1600);

        private void Layout()
        {
            width = Width;
            panel.sizeDelta = new Vector2(width, 548);
            title.anchoredPosition = new Vector2(policy != null ? -428 : 199 - width / 2, 227);
            close.sizeDelta = new Vector2(112, 48);
            close.anchoredPosition = new Vector2(width / 2 - 86, 227);
            rule.sizeDelta = new Vector2(width - 68, 2);
            int used = 0;
            float inner = width - 60;
            float split = StorageWidth;
            float span = food == null ? split : split / 2;
            if (box != null)
                Bind(box, (span - inner) / 2, span, ref used, ref boxRow, right);
            foodTitle.gameObject.SetActive(food != null);
            divider.gameObject.SetActive(food != null);
            if (food != null)
            {
                divider.anchoredPosition = new Vector2(span - inner / 2, 4);
                Bind(food, (3 * span - inner) / 2, span, ref used, ref foodRow, foodTitle);
            }
            if (bag != null)
                Bind(bag, box == null ? 0 : split / 2, box == null ? inner : inner - split, ref used, ref bagRow, left);
            left.gameObject.SetActive(bag != null);
            right.gameObject.SetActive(box != null);
            for (int i = used; i < cells.Count; i++)
                cells[i].background.gameObject.SetActive(false);
            Refresh(bag, box);
        }

        private void Bind(Inventory inventory, float center, float span, ref int used, ref int row, UnityEngine.UI.Text heading)
        {
            int columns = Mathf.Max(1, Mathf.FloorToInt(span / 90));
            int rows = (inventory.Capacity + columns - 1) / columns;
            row = Mathf.Clamp(row, 0, Mathf.Max(0, rows - 3));
            heading.rectTransform.anchoredPosition = new Vector2(center, 157);
            heading.rectTransform.sizeDelta = new Vector2(span - 10, 36);
            heading.alignment = TextAnchor.MiddleCenter;
            int start = row * columns;
            int end = Mathf.Min(inventory.Capacity, start + columns * 3);
            for (int i = start; i < end; i++)
            {
                if (used == cells.Count)
                {
                    var bg = Box(panel, "Slot", 0, 0, 84, 90, Normal);
                    var name = Label(bg.transform, 0, 12, 80, 52, "", 16, Color.white, TextAnchor.MiddleCenter);
                    cells.Add(new Cell
                    {
                        background = bg,
                        name = name,
                        quantity = Label(bg.transform, 0, -26, 74, 28, "", 17, Gold, TextAnchor.MiddleRight)
                    });
                }
                var cell = cells[used++];
                cell.inventory = inventory;
                cell.slot = i;
                var rect = cell.background.rectTransform;
                rect.gameObject.SetActive(true);
                rect.anchoredPosition = new Vector2(center + (i % columns - (columns - 1) * .5f) * 90,
                    80 - (i - start) / columns * 97);
            }
        }

        internal void Refresh(Inventory personal, Inventory storage)
        {
            inspectedSlot = -1;
            if (personal != null)
                left.text = (commanding ? "선원 소지품" : "소지품") + $"    {personal.Occupied} / {personal.Capacity}";
            if (food != null)
            {
                right.text = $"재료함  {box.Occupied}/{box.Capacity}" + Range(box, boxRow, StorageWidth / 2);
                foodTitle.text = $"음식함  {food.Occupied}/{food.Capacity}" + Range(food, foodRow, StorageWidth / 2);
            }
            else if (storage != null)
                right.text = $"보관함    {storage.Occupied} / {storage.Capacity}";
            foreach (var cell in cells)
            {
                if (!cell.background.gameObject.activeSelf)
                    continue;
                var stack = cell.inventory[cell.slot];
                cell.displayed = stack;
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
                cell.background.color = cell == selected ? Selected : cell == hover ? Hover :
                    policy != null && cell.inventory == box && policy.Mismatch(cell.slot) ? new Color32(132, 61, 43, 255) : Normal;
            }
            if (policy != null && hover != null && hover.inventory == box && policy.Mismatch(hover.slot))
            {
                if (inspectedSlot != hover.slot)
                {
                    inspectedSlot = hover.slot;
                    var destination = policy.Destination(hover.slot);
                    recommendation = policy.Locked ? "분류 불일치 · 선원 접근 잠김" :
                        destination == null ? "분류 불일치 · 보관 가능한 다른 상자 없음" :
                        $"분류 불일치 · 정리 후보  {destination.Label}";
                }
                hint = recommendation;
            }
            else
            {
                inspectedSlot = -1;
            }
            if (policy != null && hover != null && hover.inventory == box && !hover.displayed.IsEmpty &&
                policy.Item.Owner.Stock.Manager is { } manager)
            {
                int index = hover.displayed.ItemIndex;
                hint += $"  ·  품목 예약 입고 {manager.Reserved(box, index, true)} / 출고 {manager.Reserved(box, index, false)}";
            }
            status.text = hint;
            cursor.text = held;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(root, point, null, out var local);
            cursor.rectTransform.anchoredPosition = local + new Vector2(140, -22);
        }

        internal void Hide()
        {
            if (Naming)
                nameInput.DeactivateInputField();
            policy = null;
            bag = box = food = null;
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
