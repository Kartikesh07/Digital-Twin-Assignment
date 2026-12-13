using System;
using TMPro;
using UnityEngine;

namespace FactoryZones
{
    /// <summary>What is drawn over the picture while looking through a camera: its name, the time and controls.</summary>
    internal sealed class CctvOverlay
    {
        private const float Margin = 40f;
        private const float Arm = 44f;

        public readonly RectTransform Root;

        private readonly TMP_Text title;
        private readonly TMP_Text time;
        private readonly TMP_Text position;
        private readonly RoundedBox record;

        public CctvOverlay(Transform canvas, Action previous, Action next, Action exit)
        {
            Root = (RectTransform)new GameObject("CctvOverlay", typeof(RectTransform)).transform;
            Root.SetParent(canvas, false);
            Root.anchorMin = Vector2.zero;
            Root.anchorMax = Vector2.one;
            Root.offsetMin = Root.offsetMax = Vector2.zero;

            // Corner marks framing the picture.
            foreach (var corner in new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) })
            {
                var inset = new Vector2(corner.x < 0.5f ? Margin : -Margin, corner.y < 0.5f ? 90f : -76f);
                Pin(ZoneTheme.Box(Root, "Mark", 0, 0, Arm, 2, ZoneTheme.Ink, 0).rectTransform, corner, inset);
                Pin(ZoneTheme.Box(Root, "Mark", 0, 0, 2, Arm, ZoneTheme.Ink, 0).rectTransform, corner, inset);
            }

            RoundedBox header = ZoneTheme.Box(Root, "Header", 0, 0, 460, 58, ZoneTheme.Panel, 12, true);
            Pin(header.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -18f));
            record = ZoneTheme.Dot(header.transform, 18, 17, 9, ZoneTheme.Red);
            ZoneTheme.Label(header.transform, "LIVE", 34, 11, 40, 20, 11, ZoneTheme.Ink, true);
            title = ZoneTheme.Label(header.transform, "", 78, 10, 280, 22, 15, ZoneTheme.Ink, true);
            time = ZoneTheme.Label(header.transform, "", 360, 10, 82, 22, 15, ZoneTheme.Ink, true,
                TextAnchor.MiddleRight);
            ZoneTheme.Label(header.transform, "View rendered from the digital twin", 78, 32, 300, 18, 11,
                ZoneTheme.Muted);

            RoundedBox bar = ZoneTheme.Box(Root, "Controls", 0, 0, 330, 48, ZoneTheme.Panel, 12, true);
            bar.raycastTarget = true;
            Pin(bar.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 18f));
            RoundedBox back = ZoneTheme.Ghost(bar.transform, "PreviousCamera", 8, 8, 32, 32, () => previous());
            ZoneTheme.Icon(back.transform, IconKind.Back, 9, 9, 14, ZoneTheme.Ink);
            position = ZoneTheme.Label(bar.transform, "", 44, 8, 132, 32, 13, ZoneTheme.Ink, true,
                TextAnchor.MiddleCenter);
            RoundedBox forward = ZoneTheme.Ghost(bar.transform, "NextCamera", 180, 8, 32, 32, () => next());
            ZoneIcon arrow = ZoneTheme.Icon(forward.transform, IconKind.Back, 9, 9, 14, ZoneTheme.Ink);
            // The same arrow, turned round.
            arrow.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            arrow.rectTransform.anchoredPosition = new Vector2(16f, -16f);
            arrow.rectTransform.localScale = new Vector3(-1f, 1f, 1f);
            ZoneTheme.Box(bar.transform, "Divider", 224, 12, 1, 24, ZoneTheme.Edge, 0);
            RoundedBox leave = ZoneTheme.Ghost(bar.transform, "ExitCamera", 232, 8, 90, 32, () => exit());
            ZoneTheme.Icon(leave.transform, IconKind.Close, 14, 10, 12, ZoneTheme.Muted);
            ZoneTheme.Label(leave.transform, "Exit", 34, 0, 50, 32, 13, ZoneTheme.Ink, true);
        }

        // Places a top-left anchored element against a corner or edge of the screen instead.
        private static void Pin(RectTransform rect, Vector2 anchor, Vector2 offset)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = anchor;
            rect.anchoredPosition = offset;
        }

        public void Show(string cameraId, string zoneName, int number, int count)
        {
            title.text = $"{cameraId}  <color=#8B929C>{zoneName}</color>";
            position.text = $"Camera {number} of {count}";
        }

        public void Tick(string clock, float now)
        {
            time.text = clock;
            record.color = Mathf.Repeat(now, 1.4f) < 0.9f ? ZoneTheme.Red : ZoneTheme.Red * 0.35f + Color.black * 0.65f;
        }
    }
}
