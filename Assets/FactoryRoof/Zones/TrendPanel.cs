using TMPro;
using UnityEngine;

namespace FactoryZones
{
    /// <summary>Chart block with a metric selector and a last-hour / shift range switch.</summary>
    internal sealed class TrendPanel
    {
        private const float PlotLeft = 40f;
        private const int GridLines = 4;

        private readonly RectTransform root;
        private readonly RoundedBox[] grid = new RoundedBox[GridLines + 1];
        private readonly LineGraph graph;
        private readonly TMP_Text[] scale = new TMP_Text[GridLines + 1];
        private readonly TMP_Text[] times = new TMP_Text[5];
        private readonly TMP_Text title;
        private readonly TMP_Text range;
        private readonly TextTab[] tabs;
        private Trend[] trends;
        private int metric;
        private bool wholeShift;

        /// <param name="metrics">How many metrics the chart can switch between.</param>
        public TrendPanel(Transform parent, float y, float width, float height, int metrics)
        {
            root = ZoneTheme.Rect(parent, "Trend", 0, y, width, height);
            title = ZoneTheme.Label(root, "Trend", 0, 0, 200, 22, 13, ZoneTheme.Ink, true);

            RoundedBox toggle = ZoneTheme.Ghost(root, "Range", width - 90, 0, 90, 22, () =>
            {
                wholeShift = !wholeShift;
                Draw();
            });
            range = ZoneTheme.Label(toggle.transform, "", 0, 0, 86, 22, 12, ZoneTheme.Muted, false,
                TextAnchor.MiddleRight);

            tabs = new TextTab[metrics > 1 ? metrics : 0];
            for (int i = 0; i < tabs.Length; i++)
            {
                int index = i;
                float spacing = metrics > 4 ? 70f : 72f;
                tabs[i] = new TextTab(root, "", -6 + i * spacing, 28, spacing - 4f, 24, 12, () =>
                {
                    metric = index;
                    Draw();
                });
            }

            float plotWidth = width - PlotLeft - 4f;
            for (int i = 0; i <= GridLines; i++)
            {
                grid[i] = ZoneTheme.Divider(root, PlotLeft, 0, plotWidth);
                scale[i] = ZoneTheme.Label(root, "", 0, 0, PlotLeft - 8, 16, 11, ZoneTheme.Muted);
            }

            graph = ZoneTheme.Rect(root, "Plot", PlotLeft, 0, plotWidth, 10).gameObject.AddComponent<LineGraph>();
            graph.color = ZoneTheme.Blue;
            graph.raycastTarget = false;
            for (int i = 0; i < times.Length; i++)
            {
                float x = PlotLeft + plotWidth * i / (times.Length - 1);
                // The end labels line up with the ends of the plot.
                TextAnchor align = i == 0 ? TextAnchor.MiddleLeft
                    : i == times.Length - 1 ? TextAnchor.MiddleRight : TextAnchor.MiddleCenter;
                float left = i == 0 ? x : i == times.Length - 1 ? x - 48 : x - 24;
                times[i] = ZoneTheme.Label(root, "", left, 0, 48, 16, 11, ZoneTheme.Muted, false, align);
            }

            Place(y, height);
        }

        /// <summary>Moves and resizes the block, for views that have more or less above it.</summary>
        public void Place(float y, float height)
        {
            root.anchoredPosition = new Vector2(0f, -y);
            float top = tabs.Length > 0 ? 66f : 36f;
            float plotHeight = height - top - 26f;
            for (int i = 0; i <= GridLines; i++)
            {
                float lineY = top + plotHeight * i / GridLines;
                MoveDown(grid[i].rectTransform, lineY);
                MoveDown(scale[i].rectTransform, lineY - 8f);
            }

            MoveDown(graph.rectTransform, top);
            graph.rectTransform.sizeDelta = new Vector2(graph.rectTransform.sizeDelta.x, plotHeight);
            graph.SetVerticesDirty();
            foreach (TMP_Text time in times) MoveDown(time.rectTransform, top + plotHeight + 6f);
        }

        private static void MoveDown(RectTransform rect, float y) =>
            rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, -y);

        public void Show(Trend[] data)
        {
            trends = data;
            Draw();
        }

        private void Draw()
        {
            if (trends == null) return;
            metric = Mathf.Min(metric, trends.Length - 1);
            Series series = wholeShift ? trends[metric].Shift : trends[metric].LastHour;
            title.text = $"{series.Name} trend  <size=11><color=#8B929C>{series.Unit}</color></size>";
            range.text = wholeShift ? "This shift" : "Last hour";
            for (int i = 0; i < tabs.Length; i++)
            {
                tabs[i].Root.gameObject.SetActive(i < trends.Length);
                if (i >= trends.Length) continue;
                tabs[i].Text = trends[i].LastHour.Name;
                tabs[i].Active = i == metric;
            }

            Scale(series, out float low, out float high);
            for (int i = 0; i <= GridLines; i++)
                scale[i].text = (high - (high - low) * i / GridLines).ToString("#,0.##");
            graph.Show(series.Values, low, high, true);

            for (int i = 0; i < times.Length; i++)
            {
                int index = Mathf.RoundToInt((series.Labels.Count - 1) * i / (times.Length - 1f));
                times[i].text = series.Labels[index];
            }
        }

        // Fits the axis to the data, in round steps, so that changes can be seen.
        private static void Scale(Series series, out float low, out float high)
        {
            float min = float.MaxValue, max = float.MinValue;
            foreach (float value in series.Values)
            {
                min = Mathf.Min(min, value);
                max = Mathf.Max(max, value);
            }

            if (min > max) min = max = 0f;
            // A nearly flat line is kept looking flat rather than blown up into noise.
            float spread = Mathf.Max(max - min, Mathf.Abs(max) * 0.1f, 1f);
            float bottom = (min + max) * 0.5f - spread * 0.75f;
            if (min >= 0f) bottom = Mathf.Max(0f, bottom);
            float step = NiceCeiling(spread * 1.5f / GridLines);
            low = Mathf.Floor(bottom / step) * step;
            while (low + step * GridLines < max)
            {
                step = NiceCeiling(step * 1.05f);
                low = Mathf.Floor(bottom / step) * step;
            }

            high = low + step * GridLines;
            // A percentage that cannot pass 100 keeps its axis there too.
            if (series.Unit == "%" && max <= 100f && high > 100f)
            {
                low -= high - 100f;
                high = 100f;
            }
        }

        private static float NiceCeiling(float value)
        {
            if (value <= 0f) return 1f;
            float magnitude = Mathf.Pow(10f, Mathf.Floor(Mathf.Log10(value)));
            float[] steps = { 1f, 2f, 2.5f, 5f, 10f };
            foreach (float step in steps)
                if (step * magnitude >= value) return step * magnitude;
            return 10f * magnitude;
        }
    }
}
