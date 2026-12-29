using System;
using System.Collections.Generic;
using GreatVoyage.Items;
using GreatVoyage.Movement;
using GreatVoyage.Navigation;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace GreatVoyage.Grid
{
    internal sealed class CookingWindow
    {
        private sealed class Draft
        {
            internal readonly ItemDefinition[] Items = new ItemDefinition[3];
            internal int Count;
            internal void Fill(RecipeDefinition recipe)
            {
                Array.Clear(Items, 0, Items.Length);
                if (recipe)
                    for (int i = 0; i < recipe.Ingredients.Count; i++)
                        Items[i] = recipe.Ingredients[i];
            }
        }

        private enum Popup { None, Crew, Recipe, Ingredient, Settings, Storage }

        private readonly PlayerInteraction interaction;
        private readonly PlanarActor player;
        private readonly CrewGroup crew;
        private readonly RectTransform root;
        private readonly Font font;
        private readonly Sprite flame;
        private readonly Image hud;
        private readonly List<(RectTransform rect, Action action)> buttons = new();
        private static readonly Color Ink = new Color32(15, 31, 43, 255);
        private static readonly Color Tile = new Color32(44, 72, 88, 255);
        private static readonly Color Gold = new Color32(255, 209, 125, 255);
        private static readonly Color Green = new Color32(27, 116, 91, 255);
        private static readonly Color Blue = new Color32(20, 130, 175, 255);
        private RectTransform panel;
        private CookingStateMachine stove;
        private Draft[] drafts;
        private IDisposable pause;
        private Popup popup;
        private int seat, ingredient, page, first;
        private string message;
        internal bool IsOpen => pause != null;

        internal CookingWindow(PlayerInteraction interaction, PlanarActor player, CrewGroup crew)
        {
            this.interaction = interaction;
            this.player = player;
            this.crew = crew;
            font = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "Apple SD Gothic Neo", "Arial" }, 18);
            root = new GameObject("Cooking", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler))
                .GetComponent<RectTransform>();
            root.SetParent(player.transform, false);
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 102;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1040, 640);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            flame = MakeFlame();
            hud = Fire(root, 0, 0, 60, 0);
            var holder = (RectTransform)hud.transform.parent;
            holder.anchorMin = holder.anchorMax = new Vector2(.5f, 0);
            holder.anchoredPosition = new Vector2(0, 78);
            holder.gameObject.SetActive(false);
        }

        private static Sprite MakeFlame()
        {
            var texture = new Texture2D(80, 96, TextureFormat.RGBA32, false);
            for (int y = 0; y < 96; y++)
                for (int x = 0; x < 80; x++)
                {
                    float t = y / 96f;
                    float d = (x - 40) / 40f;
                    float width = Mathf.Sqrt(Mathf.Max(0, 1 - Mathf.Pow((t - .36f) / .36f, 2)));
                    bool lit = t < .36f && Mathf.Abs(d) < width ||
                        t >= .36f && (Mathf.Abs(d - .15f * Mathf.Sin(8 * t)) < 1.35f * (1 - t) ||
                        Mathf.Abs(Mathf.Abs(d) - .69f) < .9f * (.73f - t));
                    texture.SetPixel(x, y, lit ? Color.white : Color.clear);
                }
            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0, 0, 80, 96), Vector2.one * .5f);
        }

        private static Image Box(Transform parent, float x, float y, float w, float h, Color color)
        {
            var image = new GameObject("Tile", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            var rect = image.rectTransform;
            rect.SetParent(parent, false);
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(w, h);
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private Image Fire(Transform parent, float x, float y, float size, float amount)
        {
            var back = Box(parent, x, y, size, size * 1.2f, new Color32(113, 54, 48, 255));
            back.sprite = flame;
            var fill = Box(back.transform, 0, 0, size, size * 1.2f, new Color32(255, 163, 45, 255));
            fill.sprite = flame;
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Vertical;
            fill.fillOrigin = 0;
            fill.fillAmount = amount;
            return fill;
        }

        private void Label(Transform parent, float x, float y, float width, string value, Color color, int size = 17)
        {
            var label = new GameObject("Label", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            label.rectTransform.SetParent(parent, false);
            label.rectTransform.anchoredPosition = new Vector2(x, y);
            label.rectTransform.sizeDelta = new Vector2(width, 34);
            label.font = font;
            label.fontSize = size;
            label.resizeTextForBestFit = true;
            label.resizeTextMaxSize = size;
            label.resizeTextMinSize = 10;
            label.alignment = TextAnchor.MiddleCenter;
            label.color = color;
            label.text = value;
            label.raycastTarget = false;
        }

        private void Button(float x, float y, float w, float h, string title, Action action,
            Color color, Sprite icon = null, bool muted = false)
        {
            if (action == null)
                color.a = .38f;
            var tile = Box(panel, x, y, w, h, color);
            tile.name = title;
            if (action != null)
                buttons.Add((tile.rectTransform, action));
            bool tall = h >= 72;
            if (icon)
            {
                float size = tall ? h - 34 : h - 8;
                var image = Box(tile.transform, tall ? 0 : (size - w) / 2 + 6, tall ? 12 : 0, size, size,
                    muted ? new Color(1, 1, 1, .3f) : Color.white);
                image.sprite = icon;
                image.preserveAspect = true;
            }
            float shift = icon && !tall ? h / 2 : 0;
            Label(tile.transform, shift, icon && tall ? 16 - h / 2 : 0, w - 6 - shift * 2, title,
                muted || action == null ? Color.gray : Color.white);
        }

        internal void Open(CookingStateMachine machine)
        {
            stove = machine;
            pause = GameTime.Pause(PauseType.ManagementUI);
            drafts = new Draft[stove.Seats.Count];
            for (int i = 0; i < drafts.Length; i++)
            {
                var slot = stove.Seats[i];
                drafts[i] = new Draft { Count = slot.Waiting };
                drafts[i].Fill(slot.Waiting > 0 ? slot.Manual : slot.Current);
            }
            first = 0;
            popup = Popup.None;
            message = null;
            Draw();
        }

        internal void Close()
        {
            if (panel)
            {
                panel.gameObject.SetActive(false);
                Object.Destroy(panel.gameObject);
            }
            panel = null;
            buttons.Clear();
            drafts = null;
            stove = null;
            pause?.Dispose();
            pause = null;
        }

        internal void Destroy()
        {
            Close();
            Object.Destroy(flame.texture);
            Object.Destroy(flame);
            Object.Destroy(font);
            if (root)
                Object.Destroy(root.gameObject);
        }

        internal void UpdateProgress(PlanarActor actor)
        {
            var holder = hud.transform.parent.gameObject;
            if (!IsOpen && actor.Assignment is CookingStateMachine machine)
                foreach (var slot in machine.Seats)
                    if (slot.Player && slot.Anchor == machine.GetAnchor(actor))
                    {
                        holder.SetActive(true);
                        hud.fillAmount = slot.Progress;
                        return;
                    }
            holder.SetActive(false);
        }

        internal bool Continue(InventoryWindow inventory, Camera camera)
        {
            if (!stove.Item || stove.Item.Machine != stove || !stove.Item.InRange(player) ||
                stove.Required(WorkingType.Cooking) == 0)
                return false;
            if (popup == Popup.Storage)
            {
                if (!inventory.Continue(player, camera, stove))
                {
                    inventory.Close();
                    popup = Popup.None;
                    Draw();
                }
                return true;
            }
            if (Keyboard.current?.escapeKey.wasPressedThisFrame == true ||
                Mouse.current?.rightButton.wasPressedThisFrame == true)
            {
                if (popup == Popup.None)
                    return false;
                popup = Popup.None;
                Draw();
            }
            else if (Mouse.current?.leftButton.wasPressedThisFrame == true)
            {
                var point = Mouse.current.position.ReadValue();
                foreach (var button in buttons)
                    if (RectTransformUtility.RectangleContainsScreenPoint(button.rect, point))
                    {
                        message = null;
                        button.action();
                        if (popup == Popup.Storage)
                        {
                            panel.gameObject.SetActive(false);
                            inventory.Open(player, stove.Item);
                        }
                        else if (IsOpen)
                            Draw();
                        break;
                    }
            }
            return IsOpen;
        }

        private void Draw()
        {
            if (panel)
            {
                panel.gameObject.SetActive(false);
                Object.Destroy(panel.gameObject);
            }
            buttons.Clear();
            panel = Box(root, 0, 0, 1010, 590, Ink).rectTransform;
            if (popup == Popup.Settings)
            {
                DrawSettings();
                return;
            }
            Label(panel, -408, 260, 160, "화덕   /   조리", Gold, 22);
            Button(153, 260, 132, 38, "생산 설정", () => Show(Popup.Settings, 0), Blue);
            Button(301, 260, 132, 38, "재고 관리", stove.Required(WorkingType.Transport) > 0 ?
                () => popup = Popup.Storage : null, Green);
            Button(435, 260, 104, 38, "닫기  Esc", Close, Tile);
            int count = Mathf.Min(3, drafts.Length - first);
            for (int i = 0; i < count; i++)
                DrawSeat(first + i, (i - (count - 1) * .5f) * 326);
            if (first > 0)
                Button(-240, 260, 94, 36, "이전", () => first -= 3, Tile);
            if (first + count < drafts.Length)
                Button(-120, 260, 94, 36, "다음", () => first += 3, Tile);
            Label(panel, 0, -265, 960, message ?? "초상화   선원 지정     /     결과 칸   레시피 선택·회수     /     재료 칸   직접 조리", Gold);
            if (popup != Popup.None)
                DrawPopup();
        }

        private void Show(Popup kind, int index, int input = 0)
        {
            popup = kind;
            seat = index;
            ingredient = input;
            page = 0;
        }

        private void DrawSeat(int i, float x)
        {
            var slot = stove.Seats[i];
            var draft = drafts[i];
            var assignment = slot.Designation;
            string worker = stove.WorkerId(slot.Anchor);
            string id = worker ?? assignment.humanId;
            bool staffed = !string.IsNullOrEmpty(id);
            bool blocked = assignment.locked && !staffed;
            bool ready = slot.Phase == CookingPhase.Idle;
            bool manual = staffed && !slot.Player;
            bool editable = ready && !staffed && !blocked;
            var selected = stove.Recipes.Match(draft.Items[0], draft.Items[1], draft.Items[2]);
            bool known = selected && stove.Orders.Get(selected) != null;
            var result = ready ? known ? selected.Result : null : slot.Current ? slot.Current.Result : stove.Recipes.Waste;
            Box(panel, x, -2, 314, 464, new Color32(23, 45, 59, 255));
            string name = staffed ? "지정 선원" : "선원 선택";
            Sprite portrait = null;
            foreach (var member in crew.Members)
                if (member.Human.Id == id)
                {
                    name = member.Human.Name;
                    portrait = member.Visual.sprite;
                }
            Button(x - 47, 193, 200, 52, name, slot.Player ? null : () => Show(Popup.Crew, i), Tile, portrait);
            Button(x + 104, 193, 82, 52, assignment.locked ? "    잠김" : "    열림",
                slot.Player ? null : () => SetSeat(i, id, !assignment.locked), assignment.locked ? Green : Tile);
            Color metal = assignment.locked ? Gold : Color.white;
            Box(panel, x + 78, 190, 15, 12, metal);
            Box(panel, x + 73, 199, 2, 9, metal);
            Box(panel, x + 78, 203, 12, 2, metal);
            Box(panel, x + 83, 199, 2, assignment.locked ? 9 : 3, metal);
            Box(panel, x + 78, 190, 3, 6, Ink);
            bool completed = slot.Phase == CookingPhase.Completed;
            string title = result ? result.DisplayName : "레시피";
            if (completed)
                title = slot.Player ? "회수 · " + title : "입고 대기";
            Button(x - 45, 96, 145, 116, title, completed && slot.Player ? () => Collect(i) :
                !blocked && (manual || ready) ? () => Show(Popup.Recipe, i) : null, Tile, result?.FieldSprite);
            Button(x + 87, 125, 105, 44, manual ? "주문 확정" : ready ? "직접 조리" : "이어 하기",
                manual && known || editable && Array.Exists(draft.Items, item => item) ||
                slot.Player && !completed ? () => Confirm(i, manual, selected) : null, Blue);
            Button(x + 54, 72, 38, 36, "−", manual && known && draft.Count > 0 ? () => draft.Count-- : null, Green);
            Button(x + 122, 72, 38, 36, "+", manual && known && draft.Count < int.MaxValue ? () => draft.Count++ : null, Green);
            Label(panel, x + 88, 72, 31, manual ? draft.Count.ToString() : "1", Color.white);
            Fire(panel, x, -14, 64, slot.Progress);
            Label(panel, x, -73, 300, blocked ? "사용 중지" : manual ?
                $"다음  {(known ? selected.Result.DisplayName : "선택 전")}   ·   대기 {slot.Waiting}회" :
                ready ? "재료 선택" : $"{slot.Progress:P0}", Gold);
            for (int j = 0; j < 3; j++)
            {
                int n = j;
                var item = draft.Items[j];
                float px = x + (j - 1) * 99;
                float py = j == 1 ? -174 : -143;
                Box(panel, px, py, 94, 96, editable ? Tile : new Color(.35f, .54f, .64f, .22f));
                Button(px, py, 90, 92, item ? item.DisplayName : "비어 있음",
                    editable ? () => Show(Popup.Ingredient, i, n) : null, Ink, item?.FieldSprite);
            }
        }

        private void SetSeat(int index, string id, bool locked)
        {
            var anchor = stove.Seats[index].Anchor;
            var worker = stove.WorkerId(anchor);
            if (!locked && !string.IsNullOrEmpty(id) && worker != null && worker != id)
            {
                message = "현재 작업자를 교체하려면 자리를 잠근 후 선원을 선택하세요.";
                return;
            }
            if (!stove.SetSeat(anchor, id, locked))
                message = "자리 지정을 변경할 수 없습니다.";
        }

        private void Collect(int index)
        {
            if (!stove.Collect(player, index))
                message = "가방에 결과물을 모두 넣을 공간이 필요합니다.";
            else
            {
                message = "가방에 수납했습니다.";
                drafts[index].Fill(null);
            }
        }

        private void Confirm(int index, bool manual, RecipeDefinition recipe)
        {
            var draft = drafts[index];
            if (manual)
            {
                message = stove.Orders.SetManual(index, recipe, draft.Count) ?
                    $"자리 {index + 1}   ·   대기 {draft.Count}회로 변경했습니다." : "주문을 확인하세요.";
                return;
            }
            if (interaction.StartCooking(stove.Item, index, draft.Items))
                Close();
            else
                message = "가방과 화덕 재료함의 수량 또는 자리 상태를 확인하세요.";
        }

        private void DrawSettings()
        {
            const int pageSize = 4;
            Label(panel, -380, 254, 212, "화덕   /   생산 설정", Gold, 22);
            Label(panel, 20, 254, 510, "이 화덕에 즉시 적용   ·   최소 재고 0은 자동 생산 중지", Color.white);
            Button(420, 254, 130, 40, "뒤로  Esc", () => popup = Popup.None, Tile);
            Label(panel, -385, 185, 184, "요리  /  회당 생산", Gold);
            Label(panel, -237, 185, 100, "현재 재고", Gold);
            Label(panel, -101, 185, 154, "최소 재고", Gold);
            Label(panel, 77, 185, 154, "목표 재고", Gold);
            Label(panel, 218, 185, 104, "자동 대기", Gold);
            Label(panel, 330, 185, 104, "수동 대기", Gold);
            Label(panel, 437, 185, 96, "조리 중", Gold);

            int total = 0;
            foreach (var recipe in stove.Recipes.Recipes)
            {
                var order = stove.Orders.Get(recipe);
                if (order == null)
                    continue;
                int row = total++ - page * pageSize;
                if (row < 0 || row >= pageSize)
                    continue;

                float y = 132 - row * 80;
                Box(panel, 0, y, 970, 58, new Color32(23, 45, 59, 255));
                long manual = 0;
                int running = 0;
                foreach (var slot in stove.Seats)
                {
                    if (slot.Manual == recipe)
                        manual += slot.Waiting;
                    if (slot.Current == recipe && slot.Phase == CookingPhase.Cooking)
                        running++;
                }
                Label(panel, -385, y, 182, $"{recipe.Result.DisplayName}  × {recipe.ResultCount}", Color.white);
                Label(panel, -237, y, 94, $"{stove.Item.FoodStorage.CountOf(order.Product)}개", Color.white);
                StockControl(-101, y, order.Minimum, 0, order.Target,
                    n => stove.Orders.Configure(recipe, n, order.Target));
                StockControl(77, y, order.Target, order.Minimum, int.MaxValue,
                    n => stove.Orders.Configure(recipe, order.Minimum, n));
                Label(panel, 218, y, 100, order.Minimum == 0 ? "꺼짐" : $"{order.Waiting}회",
                    order.Minimum == 0 ? Color.gray : Gold);
                Label(panel, 330, y, 100, $"{manual}회", Color.white);
                Label(panel, 437, y, 94, $"{running}회", Color.white);
                var bag = stove.Item.Storage;
                var manager = stove.Item.Owner.Stock.Manager;
                string supply = "재료함 보유 / 입고 예약";
                for (int i = 0; i < recipe.Ingredients.Count; i++)
                {
                    var ingredient = recipe.Ingredients[i];
                    if (!ingredient || !bag.Catalog.TryGetIndex(ingredient.ItemId, out int index))
                        continue;
                    bool repeated = false;
                    for (int j = 0; j < i; j++)
                        repeated |= recipe.Ingredients[j] == ingredient;
                    if (!repeated)
                        supply += $"   ·   {ingredient.DisplayName} {bag.CountOf(index)} / {manager?.Reserved(bag, index, true) ?? 0}";
                }
                Label(panel, 0, y - 39, 958, supply, Color.white, 15);
            }
            if (total == 0)
                Label(panel, 0, 0, 500, "발견한 레시피가 없습니다.", Color.white);
            if (page > 0)
                Button(-120, -196, 94, 36, "이전", () => page--, Tile);
            if (total > (page + 1) * pageSize)
                Button(120, -196, 94, 36, "다음", () => page++, Tile);
            Label(panel, 0, -196, 100, $"{page + 1} / {Mathf.Max(1, (total + pageSize - 1) / pageSize)}", Gold);
            Label(panel, 0, -253, 952, "음식함 재고가 최소 미만이면 목표까지 보충합니다. 대기 횟수에는 조리 중인 작업이 포함되지 않습니다.", Color.white);
        }

        private void StockControl(float x, float y, int value, int lower, int upper, Action<int> change)
        {
            Button(x - 59, y, 38, 38, "−", value > lower ? () => change(value - 1) : null, Green);
            Label(panel, x, y, 78, value.ToString(), Color.white, 19);
            Button(x + 59, y, 38, 38, "+", value < upper ? () => change(value + 1) : null, Green);
        }

        private void DrawPopup()
        {
            buttons.Clear();
            Box(panel, 0, 0, 1010, 590, new Color(0, 0, 0, .78f));
            Box(panel, 0, 0, 720, 470, Ink);
            Label(panel, -165, 194, 330, popup == Popup.Crew ? "선원 지정" :
                popup == Popup.Recipe ? "발견한 레시피" : "조리 재료", Gold, 22);
            Button(280, 194, 104, 36, "뒤로", () => popup = Popup.None, Tile);
            int total = 0;
            void Option(string text, Sprite icon, Action select, bool muted = false)
            {
                int cell = total++ - page * 12;
                if (cell < 0 || cell >= 12)
                    return;
                Button(-246 + cell % 4 * 164, 108 - cell / 4 * 110, 155, 100, text,
                    () => { select(); popup = Popup.None; }, Tile, icon, muted);
            }

            var draft = drafts[seat];
            if (popup == Popup.Crew)
            {
                bool locked = stove.Seats[seat].Designation.locked;
                Option("지정 해제", null, () =>
                {
                    var slot = stove.Seats[seat];
                    // Keep an unfinished batch from immediately attracting a replacement.
                    bool hold = slot.Phase == CookingPhase.Cooking || slot.Waiting > 0 ||
                        stove.WorkerId(slot.Anchor) != null;
                    SetSeat(seat, null, locked || hold);
                    if (hold)
                        message = "지정 해제 · 작업을 보존했습니다. 선원을 지정하거나 잠금을 풀면 재개합니다.";
                });
                foreach (var member in crew.Members)
                    Option(member.Human.Name, member.Visual.sprite, () => SetSeat(seat, member.Human.Id, locked));
            }
            else if (popup == Popup.Recipe)
            {
                foreach (var recipe in stove.Recipes.Recipes)
                {
                    if (stove.Orders.Get(recipe) == null)
                        continue;
                    bool enough = stove.CanSupply(recipe);
                    Option(recipe.Result.DisplayName + (enough ? "" : " · 부족"), recipe.Result.FieldSprite, () =>
                    {
                        draft.Fill(recipe);
                        draft.Count = Mathf.Max(1, draft.Count);
                    }, !enough);
                }
            }
            else
            {
                Option("선택 안 함", null, () => draft.Items[ingredient] = null);
                var catalog = player.Inventory.Catalog;
                for (int i = 0; i < catalog.Count; i++)
                {
                    var item = catalog[i];
                    long count = stove.AvailableIngredients(i, player.Inventory);
                    for (int j = 0; j < draft.Items.Length; j++)
                        if (j != ingredient && draft.Items[j] == item)
                            count--;
                    if (count > 0)
                        Option($"{item.DisplayName} × {count}", item.FieldSprite, () => draft.Items[ingredient] = item);
                }
            }
            if (page > 0)
                Button(-126, -199, 92, 36, "이전", () => page--, Tile);
            if (total > (page + 1) * 12)
                Button(126, -199, 92, 36, "다음", () => page++, Tile);
            Label(panel, 0, -199, 110, $"{page + 1} / {Mathf.Max(1, (total + 11) / 12)}", Gold);
        }
    }
}
