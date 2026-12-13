using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FactoryZones
{
    /// <summary>Timeline for going back through the shift, with a button to return to live data.</summary>
    internal sealed class ReplayBar
    {
        private const float Width = 620f;

        public readonly RectTransform Root;

        private readonly Slider slider;
        private readonly TMP_Text clock;
        private readonly RoundedBox live;

        /// <param name="seek">Frame to show, or -1 for live.</param>
        public ReplayBar(Transform canvas, Action<int> seek)
        {
            RoundedBox panel = ZoneTheme.Box(canvas, "ReplayBar", 0, 0, Width, 52, ZoneTheme.Panel, 12, true);
            panel.raycastTarget = true;
            Root = panel.rectTransform;
            Root.anchorMin = Root.anchorMax = Root.pivot = Vector2.zero;
            Root.anchoredPosition = new Vector2(18f, 18f);

            ZoneTheme.Label(Root, "Replay shift", 16, 0, 100, 52, 12, ZoneTheme.Muted);

            // The hit area is taller than the visible track.
            RoundedBox area = ZoneTheme.Box(Root, "Slider", 122, 12, 346, 28, Color.clear, 0);
            area.raycastTarget = true;
            ZoneTheme.Box(area.transform, "Track", 0, 12, 346, 4, ZoneTheme.Edge, 2);
            RectTransform travel = ZoneTheme.Rect(area.transform, "Travel", 8, 0, 330, 28);
            RoundedBox handle = ZoneTheme.Box(travel, "Handle", 0, 0, 16, 16, ZoneTheme.Blue, 8);
            handle.raycastTarget = true;
            handle.rectTransform.pivot = new Vector2(0.5f, 0.5f);

            slider = area.gameObject.AddComponent<Slider>();
            slider.transition = Selectable.Transition.None;
            slider.navigation = new Navigation { mode = Navigation.Mode.None };
            slider.targetGraphic = handle;
            slider.handleRect = handle.rectTransform;
            // The slider stretches the handle to the travel height, so size it from its anchors.
            handle.rectTransform.sizeDelta = new Vector2(16f, -12f);
            slider.wholeNumbers = true;
            slider.onValueChanged.AddListener(value => seek(value >= slider.maxValue ? -1 : (int)value));

            clock = ZoneTheme.Label(Root, "", 478, 0, 56, 52, 14, ZoneTheme.Ink, true, TextAnchor.MiddleCenter);
            RoundedBox button = ZoneTheme.Box(Root, "Live", Width - 76, 11, 62, 30, ZoneTheme.Raised, 7);
            live = ZoneTheme.Dot(button.transform, 14, 12, 7, ZoneTheme.Grey);
            ZoneTheme.Label(button.transform, "Live", 27, 0, 30, 30, 12, ZoneTheme.Ink, true);
            ZoneTheme.MakeButton(button, () => seek(-1));
        }

        public void Show(IZoneDataSource data)
        {
            int last = Mathf.Max(0, data.FrameCount - 1);
            slider.maxValue = last;
            slider.SetValueWithoutNotify(data.ReplayFrame < 0 ? last : data.ReplayFrame);
            clock.text = data.ShownClock;
            live.color = data.ReplayFrame < 0 && data.Link == LinkState.Live ? ZoneTheme.Green : ZoneTheme.Grey;
        }
    }
}
