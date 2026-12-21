using UnityEngine;
using UnityEngine.UI;

namespace GreatVoyage
{
    [RequireComponent(typeof(WorldClock))]
    public sealed class ClockHud : MonoBehaviour
    {
        private static readonly string[] Periods = { "새벽", "아침", "낮", "저녁", "밤" };
        private WorldClock world;
        private Text label;
        private Font font;
        private TimeRules displayedRules;
        private long minute = -1;
        private float speed;
        private PauseTarget targets;

        private void Awake()
        {
            world = GetComponent<WorldClock>();
            var canvas = new GameObject("Clock HUD", typeof(Canvas), typeof(CanvasScaler)).GetComponent<Canvas>();
            canvas.transform.SetParent(transform, false);
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 110;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1040, 640);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

            var panel = new GameObject("Time", typeof(Image)).GetComponent<Image>();
            panel.transform.SetParent(canvas.transform, false);
            panel.raycastTarget = false;
            panel.color = new Color32(16, 33, 45, 240);
            var rect = panel.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, 1);
            rect.anchoredPosition = new Vector2(0, -5);
            rect.sizeDelta = new Vector2(360, 36);

            label = new GameObject("Date and time", typeof(Text)).GetComponent<Text>();
            label.transform.SetParent(rect, false);
            label.rectTransform.sizeDelta = rect.sizeDelta;
            label.raycastTarget = false;
            font = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "Apple SD Gothic Neo",
                "Noto Sans CJK KR", "Arial" }, 18);
            label.font = font;
            label.fontSize = 17;
            label.alignment = TextAnchor.MiddleCenter;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 12;
            label.resizeTextMaxSize = 17;
        }

        private void LateUpdate()
        {
            if (world.Clock == null)
                return;
            var now = world.Clock.Now;
            if (displayedRules == world.Clock.Rules && minute == now.TotalSeconds / 60 && speed == GameTime.Speed && targets == GameTime.Targets)
                return;

            displayedRules = world.Clock.Rules;
            minute = now.TotalSeconds / 60;
            speed = GameTime.Speed;
            targets = GameTime.Targets;
            string weekday = world.Clock.Rules.DaysPerWeek == 7 ? "월화수목금토일"[now.Weekday - 1].ToString()
                : $"{now.Weekday}일차";
            string state = (targets & PauseTarget.WorldTime) != 0 ? "  정지" :
                targets != PauseTarget.None ? "  부분 정지" : "";
            label.text = $"{now.Year}년 {now.Month}월 {now.Day}일 ({weekday})    " +
                $"<color=#FFD384>{now.Hour:00}:{now.Minute:00}</color>  {Periods[(int)now.Period]}    ×{speed:0.##}{state}";
        }

        private void OnDestroy()
        {
            if (font)
                Destroy(font);
        }
    }
}
