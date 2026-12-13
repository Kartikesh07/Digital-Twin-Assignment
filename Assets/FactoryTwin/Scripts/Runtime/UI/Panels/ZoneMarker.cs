using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Events;

namespace FactoryZones
{
    /// <summary>
    /// A small label floating over a zone or a machine: state dot, name and, when there are any, the number
    /// of alerts. A zone label stands on a short line and opens up with one more line under the pointer.
    /// </summary>
    internal sealed class ZoneMarker : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        private const float Pad = 10f;
        private const float NameLeft = 23f;

        private RectTransform root;
        private RectTransform chip;
        private RoundedBox chipBox;
        private RoundedBox stem;
        private RoundedBox foot;
        private RoundedBox dot;
        private TMP_Text label;
        private TMP_Text count;
        private TMP_Text figure;
        private TMP_Text detail;
        private float chipHeight;
        private bool hovered;
        private bool selected;
        private bool emphasis;
        private float age;
        private float size = 1f;
        private CanvasGroup group;

        public RectTransform Root => root;

        /// <summary>How long after appearing the label waits before popping in.</summary>
        public float Delay { get; set; }

        public bool Hovered => hovered;

        /// <summary>Makes the label behave as if pointed at, for when the thing it names is.</summary>
        public bool Emphasis
        {
            set
            {
                if (emphasis == value) return;
                emphasis = value;
                if (value) root.SetAsLastSibling();
                Layout();
            }
        }

        /// <param name="stemHeight">Length of the line down to the spot being labelled; zero for none.</param>
        public static ZoneMarker Create(Transform canvas, float height, float stemHeight, UnityAction action)
        {
            RectTransform rect = ZoneTheme.Rect(canvas, "Marker", 0, 0, 80, height + stemHeight);
            rect.pivot = new Vector2(0.5f, 0f);
            var marker = rect.gameObject.AddComponent<ZoneMarker>();
            marker.Build(rect, height, stemHeight, action);
            rect.gameObject.SetActive(false);
            return marker;
        }

        private void Build(RectTransform rect, float height, float stemHeight, UnityAction action)
        {
            root = rect;
            chipHeight = height;
            group = rect.gameObject.AddComponent<CanvasGroup>();

            stem = ZoneTheme.Box(root, "Stem", 0, 0, 2f, stemHeight, ZoneTheme.Panel, 0f);
            Anchor(stem.rectTransform, new Vector2(0.5f, 0f), Vector2.zero);
            stem.gameObject.SetActive(stemHeight > 0f);
            // A ringed point marks the spot the line stands on.
            foot = ZoneTheme.Dot(stem.transform, 0, 0, 9, ZoneTheme.Panel);
            Anchor(foot.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero);
            RectTransform centre = ZoneTheme.Dot(foot.transform, 0, 0, 5, ZoneTheme.Ink).rectTransform;
            centre.anchorMin = centre.anchorMax = centre.pivot = new Vector2(0.5f, 0.5f);
            centre.anchoredPosition = Vector2.zero;

            chipBox = ZoneTheme.Box(root, "Chip", 0, 0, 80, height, ZoneTheme.Panel, 8, true);
            chip = chipBox.rectTransform;
            Anchor(chip, new Vector2(0.5f, 0f), new Vector2(0f, stemHeight));
            ZoneTheme.MakeButton(chipBox, action);

            dot = ZoneTheme.Dot(chip, Pad, (height - 7f) * 0.5f, 7, ZoneTheme.Grey);
            label = ZoneTheme.Label(chip, "", NameLeft, 0, 10, height, 12, ZoneTheme.Ink, true);
            figure = ZoneTheme.Label(chip, "", 0, 0, 20, height, 12, ZoneTheme.Ink, true);
            count = ZoneTheme.Label(chip, "", 0, 0, 20, height, 12, ZoneTheme.Amber, true);
            detail = ZoneTheme.Label(chip, "", Pad, height - 6f, 10, 18, 11, ZoneTheme.Muted);
            detail.gameObject.SetActive(false);
        }

        private static void Anchor(RectTransform rect, Vector2 pivot, Vector2 position)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
            rect.pivot = pivot;
            rect.anchoredPosition = position;
        }

        public void Show(string title, Color state, int alerts, string more, float? oee = null)
        {
            dot.color = state;
            string number = alerts > 0 ? alerts.ToString() : "";
            string extra = more ?? "";
            string value = oee.HasValue ? $"<color=#8B929C>OEE</color> {oee.Value:0}%" : "";
            count.color = state;
            if (label.text == title && count.text == number && detail.text == extra && figure.text == value) return;
            figure.text = value;
            label.text = title;
            count.text = number;
            detail.text = extra;
            Layout();
        }

        public bool Selected
        {
            set
            {
                if (selected == value) return;
                selected = value;
                Highlight();
            }
        }

        public void OnPointerEnter(PointerEventData data)
        {
            hovered = true;
            // Drawn over its neighbours while it is open.
            root.SetAsLastSibling();
            Layout();
        }

        public void OnPointerExit(PointerEventData data)
        {
            hovered = false;
            Layout();
        }

        private void OnEnable()
        {
            age = 0f;
            if (group == null) return;
            group.alpha = 0f;
            root.localScale = Vector3.zero;
        }

        private void Update()
        {
            age += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            float t = Mathf.Clamp01((age - Delay) / 0.34f);
            // Overshoots a touch and settles.
            float back = t - 1f;
            float pop = 1f + 2.4f * back * back * back + 1.4f * back * back;
            size = Mathf.MoveTowards(size, hovered || emphasis ? 1.07f : 1f, Time.unscaledDeltaTime);
            group.alpha = Mathf.Clamp01(t * 2.5f);
            root.localScale = Vector3.one * (Mathf.Lerp(0.55f, 1f, pop) * size);
        }

        private void OnDisable()
        {
            if (!hovered && !emphasis) return;
            hovered = emphasis = false;
            Layout();
        }

        private void Layout()
        {
            float nameWidth = label.preferredWidth;
            float countWidth = count.text == "" ? 0f : count.preferredWidth + 8f;
            float figureWidth = figure.text == "" ? 0f : figure.preferredWidth + 10f;
            float width = NameLeft + nameWidth + figureWidth + countWidth + Pad;
            bool open = (hovered || emphasis) && detail.text != "";
            if (open) width = Mathf.Max(width, detail.preferredWidth + 2f * Pad);
            label.rectTransform.sizeDelta = new Vector2(nameWidth, chipHeight);
            figure.rectTransform.anchoredPosition = new Vector2(NameLeft + nameWidth + 10f, 0f);
            count.rectTransform.anchoredPosition = new Vector2(NameLeft + nameWidth + figureWidth + 8f, 0f);
            detail.gameObject.SetActive(open);
            chip.sizeDelta = new Vector2(width, open ? chipHeight + 16f : chipHeight);
            root.sizeDelta = new Vector2(width, root.sizeDelta.y);
            Highlight();
        }

        private void Highlight()
        {
            bool lit = selected || hovered || emphasis;
            chipBox.BorderColor = lit ? ZoneTheme.Blue : ZoneTheme.Edge;
            stem.color = foot.color = lit ? ZoneTheme.Blue : ZoneTheme.Panel;
            chipBox.SetVerticesDirty();
        }
    }
}
