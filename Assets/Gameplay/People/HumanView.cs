using System.Collections.Generic;
using UnityEngine;

namespace GreatVoyage.People
{
    internal sealed class HumanView
    {
        private readonly RectTransform root;
        private readonly Font font;
        private readonly UnityEngine.UI.Text title, left, right, footer;
        private readonly UnityEngine.UI.Text[] rows = new UnityEngine.UI.Text[16];

        internal HumanView(Transform parent)
        {
            font = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "Apple SD Gothic Neo",
                "Noto Sans CJK KR", "Arial" }, 20);
            root = new GameObject("Human ledger", typeof(RectTransform), typeof(Canvas),
                typeof(UnityEngine.UI.CanvasScaler)).GetComponent<RectTransform>();
            root.SetParent(parent, false);
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            var scaler = root.GetComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1040, 640);
            scaler.screenMatchMode = UnityEngine.UI.CanvasScaler.ScreenMatchMode.Expand;
            var shade = Rect("Shade", 0, 0, 0, 0);
            shade.anchorMin = Vector2.zero;
            shade.anchorMax = Vector2.one;
            shade.gameObject.AddComponent<UnityEngine.UI.Image>().color = new Color32(3, 12, 20, 205);
            Rect("Ledger", 0, 0, 980, 548).gameObject.AddComponent<UnityEngine.UI.Image>().color =
                new Color32(16, 33, 45, 255);
            var gold = new Color32(255, 211, 132, 255);
            title = Label("Person", 0, 222, 912, 28, gold);
            left = Label("Left", -232, 154, 444, 22, gold);
            right = Label("Right", 232, 154, 444, 22, gold);
            for (int i = 0; i < rows.Length; i++)
                rows[i] = Label($"Row {i}", i < 8 ? -232 : 232, 108 - i % 8 * 39, 444, 19, Color.white);
            foreach (int y in new[] { 187, -199 })
                Rect("Rule", 0, y, 912, 2).gameObject.AddComponent<UnityEngine.UI.Image>().color =
                    new Color32(51, 84, 96, 255);
            footer = Label("Controls", 0, -234, 912, 17, Color.white);
        }

        private RectTransform Rect(string name, float x, float y, float width, float height)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(root, false);
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(width, height);
            return rect;
        }

        private UnityEngine.UI.Text Label(string name, int x, int y, int width, int size, Color color)
        {
            var label = Rect(name, x, y, width, 38).gameObject.AddComponent<UnityEngine.UI.Text>();
            label.font = font;
            label.fontSize = size;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 12;
            label.resizeTextMaxSize = size;
            label.supportRichText = false;
            label.alignment = TextAnchor.MiddleLeft;
            label.color = color;
            return label;
        }

        internal void Show(string heading, string first, string second, List<string> a, List<string> b,
            int offset, int pages)
        {
            root.gameObject.SetActive(true);
            title.text = heading;
            left.text = first;
            right.text = second;
            for (int i = 0; i < rows.Length; i++)
            {
                var column = i < 8 ? a : b;
                int line = offset * 8 + i % 8;
                rows[i].text = line < column.Count ? column[line] : "";
            }
            footer.text = "← →  인물 전환      ↑ ↓  인물 정보 / 소지품·경력      C · Esc  닫기" +
                (pages > 1 ? $"      PgUp / PgDn   {offset + 1} / {pages}" : "");
        }

        internal void Hide()
        {
            if (root)
                root.gameObject.SetActive(false);
        }

        internal void Destroy()
        {
            if (root)
                Object.Destroy(root.gameObject);
            Object.Destroy(font);
        }
    }
}
