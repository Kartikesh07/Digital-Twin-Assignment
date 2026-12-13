using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace FactoryZones
{
    /// <summary>Facility information for the interior view: the light switch and every zone at a glance.</summary>
    internal sealed class InteriorPanel
    {
        public const float Width = 264f;
        private const float RowHeight = 28f;

        public readonly RectTransform Root;

        private readonly TMP_Text summary;
        private readonly TMP_Text switchText;
        private readonly RoundedBox switchTrack;
        private readonly RoundedBox switchKnob;
        private readonly RoundedBox[] dots;
        private readonly TMP_Text[] counts;

        public InteriorPanel(Transform canvas, IReadOnlyList<string> zoneNames, Action<int> open, Action toggleLights,
            Action cameras)
        {
            float height = 126f + zoneNames.Count * RowHeight;
            RoundedBox panel = ZoneTheme.Box(canvas, "InteriorPanel", 18, 64, Width, height, ZoneTheme.Panel, 12, true);
            panel.raycastTarget = true;
            Root = panel.rectTransform;

            ZoneTheme.Label(Root, "Factory interior", 16, 12, 200, 22, 16, ZoneTheme.Ink, true);
            summary = ZoneTheme.Label(Root, "", 16, 36, Width - 32, 18, 12, ZoneTheme.Muted);
            RoundedBox cctv = ZoneTheme.Ghost(Root, "Cameras", Width - 42, 10, 30, 30, () => cameras());
            ZoneTheme.Icon(cctv.transform, IconKind.Camera, 8, 8, 14, ZoneTheme.Muted);
            ZoneTheme.Divider(Root, 1, 62, Width - 2);

            ZoneTheme.Label(Root, "Interior lighting", 16, 68, 150, 28, 12, ZoneTheme.Ink);
            switchText = ZoneTheme.Label(Root, "", Width - 90, 68, 30, 28, 11, ZoneTheme.Muted, false,
                TextAnchor.MiddleRight);
            switchTrack = ZoneTheme.Box(Root, "LightSwitch", Width - 52, 73, 36, 18, ZoneTheme.Blue, 9);
            switchKnob = ZoneTheme.Box(switchTrack.transform, "Knob", 20, 2, 14, 14, ZoneTheme.Ink, 7);
            ZoneTheme.MakeButton(switchTrack, () => toggleLights());
            ZoneTheme.Divider(Root, 1, 101, Width - 2);

            ZoneTheme.Label(Root, "Zone", 26, 104, 150, 18, 11, ZoneTheme.Muted);
            ZoneTheme.Label(Root, "People", Width - 76, 104, 60, 18, 11, ZoneTheme.Muted, false,
                TextAnchor.MiddleRight);
            dots = new RoundedBox[zoneNames.Count];
            counts = new TMP_Text[zoneNames.Count];
            for (int i = 0; i < zoneNames.Count; i++)
            {
                int index = i;
                RoundedBox row = ZoneTheme.Ghost(Root, zoneNames[i], 6, 122 + i * RowHeight, Width - 12, RowHeight,
                    () => open(index));
                // Placed beside the row, not inside it, so they do not fade with its background.
                float y = 122 + i * RowHeight;
                dots[i] = ZoneTheme.Dot(Root, 16, y + 11, 6, ZoneTheme.Grey);
                ZoneTheme.Label(Root, zoneNames[i], 30, y, 200, RowHeight, 12, ZoneTheme.Ink);
                counts[i] = ZoneTheme.Label(Root, "", Width - 66, y, 50, RowHeight, 12, ZoneTheme.Muted, false,
                    TextAnchor.MiddleRight);
            }
        }

        public void ShowLights(bool on)
        {
            switchText.text = on ? "On" : "Off";
            switchTrack.color = on ? ZoneTheme.Blue : ZoneTheme.Raised;
            switchKnob.rectTransform.anchoredPosition = new Vector2(on ? 20f : 2f, -2f);
        }

        public void Show(string summaryText, IReadOnlyList<Color> status, IReadOnlyList<int> people)
        {
            summary.text = summaryText;
            for (int i = 0; i < dots.Length; i++)
            {
                dots[i].color = i < status.Count ? status[i] : ZoneTheme.Grey;
                counts[i].text = i < people.Count ? people[i].ToString() : "–";
            }
        }
    }
}
