using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace FactoryZones
{
    /// <summary>The shared zone card: Overview and People tabs, plus a per-machine view.</summary>
    internal sealed class ZoneCard
    {
        public const float Width = 392f;
        private const float Height = 796f;
        private const float Pad = 20f;
        private const float Inner = Width - 2f * Pad;
        private const float BodyTop = 116f;
        private const int AlertRows = 2;
        // Room OEE takes at the top of a zone's card and of a machine's.
        private const float ZoneOeeHeight = 88f;
        private const float UnitOeeHeight = 62f;

        // One number with its name, and for states a dot in the state's colour.
        private sealed class Tile
        {
            public TMP_Text Label;
            public TMP_Text Value;
            public RoundedBox Dot;
            public RectTransform Box;

            public void Set(Stat stat, int unitSize)
            {
                Label.text = stat.Label;
                Value.text = string.IsNullOrEmpty(stat.Unit)
                    ? stat.Value
                    : $"{stat.Value} <size={unitSize}><color=#8B929C>{stat.Unit}</color></size>";
                if (Dot != null)
                {
                    bool none = stat.Value == "0";
                    bool state = stat.Color == ZoneTheme.Green || stat.Color == ZoneTheme.Amber ||
                        stat.Color == ZoneTheme.Red || stat.Color == ZoneTheme.Grey;
                    Value.color = none ? ZoneTheme.Muted : ZoneTheme.Ink;
                    Dot.gameObject.SetActive(state && !none);
                    Dot.color = stat.Color;
                    return;
                }

                // Readings stay white unless they need looking at.
                Value.color = stat.Color == ZoneTheme.Amber || stat.Color == ZoneTheme.Red ? stat.Color : ZoneTheme.Ink;
            }
        }

        private sealed class AlertList
        {
            public TMP_Text Heading;
            public readonly TMP_Text[] Texts = new TMP_Text[AlertRows];
            public readonly TMP_Text[] Times = new TMP_Text[AlertRows];
            public readonly RoundedBox[] Dots = new RoundedBox[AlertRows];

            public void Set(List<Alert> alerts)
            {
                Heading.text = alerts.Count == 0 ? "Alerts" : $"Alerts  <color=#8B929C>{alerts.Count}</color>";
                if (alerts.Count > AlertRows)
                    Heading.text += $"  <size=11><color=#8B929C>· {alerts.Count - AlertRows} not shown</color></size>";
                for (int i = 0; i < AlertRows; i++)
                {
                    bool used = i < alerts.Count;
                    Dots[i].gameObject.SetActive(used || i == 0);
                    Dots[i].color = used ? alerts[i].Color : ZoneTheme.Green;
                    Texts[i].text = used ? alerts[i].Text : i == 0 ? "No active alerts" : "";
                    Times[i].text = used && !string.IsNullOrEmpty(alerts[i].Since) ? alerts[i].Since : "";
                    // Long messages end in an ellipsis before they reach the time.
                    Texts[i].rectTransform.sizeDelta = new Vector2(Times[i].text == "" ? Inner - 16f : Inner - 60f, 20f);
                }
            }
        }

        // Availability, performance and quality: the shares OEE is made of.
        private sealed class Shares
        {
            private readonly TMP_Text[] values = new TMP_Text[3];

            public Shares(Transform parent, float x, float y, float column)
            {
                string[] names = { "Availability", "Performance", "Quality" };
                for (int i = 0; i < names.Length; i++)
                {
                    ZoneTheme.Label(parent, names[i], x + i * column, y, column, 16, 11, ZoneTheme.Muted);
                    values[i] = ZoneTheme.Label(parent, "", x + i * column, y + 18, column, 26, 19, ZoneTheme.Ink, true);
                }
            }

            public void Set(Effectiveness of)
            {
                float[] shares = { of.Availability, of.Performance, of.Quality };
                for (int i = 0; i < shares.Length; i++)
                    values[i].text = $"{shares[i]:0}<size=11><color=#8B929C> %</color></size>";
            }
        }

        public readonly RectTransform Root;

        private readonly RectTransform zoneShares;
        private readonly Shares zoneFigures;
        private readonly TMP_Text rateLine;
        private readonly RectTransform lower;
        private readonly RectTransform unitShares;
        private readonly TMP_Text unitOee;
        private readonly Shares unitFigures;
        private readonly RectTransform unitBody;
        private readonly RoundedBox statusDot;
        private readonly TMP_Text title;
        private readonly TMP_Text subtitle;
        private readonly TMP_Text stateBadge;
        private readonly ZoneIcon cameraIcon;
        private readonly RoundedBox backButton;
        private readonly TextTab[] tabs = new TextTab[2];
        private readonly RectTransform overview;
        private readonly RectTransform machine;
        private readonly RectTransform people;

        private readonly Tile[] strip = new Tile[5];
        private readonly TMP_Text rateTitle;
        private readonly TMP_Text rate;
        private readonly TMP_Text rateDelta;
        private readonly LineGraph spark;
        private readonly Tile[] tiles = new Tile[3];
        private readonly TMP_Text progressTitle;
        private readonly TMP_Text progressText;
        private readonly RoundedBox progressFill;
        private readonly AlertList zoneAlerts;
        private readonly TrendPanel zoneTrend;

        private readonly TMP_Text jobHeading;
        private readonly TMP_Text jobName;
        private readonly TMP_Text jobDetail;
        private readonly TMP_Text jobRemaining;
        private readonly RoundedBox jobFill;
        private readonly TMP_Text[] rowTitles = new TMP_Text[3];
        private readonly Tile[][] rows = new Tile[3][];
        private readonly TextTab[] pages = new TextTab[3];
        private readonly CanvasGroup overviewGroup;
        private readonly CanvasGroup machineGroup;
        private readonly CanvasGroup peopleGroup;
        private readonly TMP_Text waiting;
        private UnitSnapshot shownUnit;
        private int page;
        private readonly AlertList unitAlerts;
        private readonly TrendPanel unitTrend;

        private readonly TMP_Text occupancy;
        private readonly RoundedBox occupancyFill;
        private readonly TMP_Text entries;
        private readonly TMP_Text peakOccupancy;
        private readonly TMP_Text peakHour;
        private readonly RoundedBox[] bars = new RoundedBox[8];
        private readonly TMP_Text[] barValues = new TMP_Text[8];
        private readonly TMP_Text[] barLabels = new TMP_Text[8];
        private readonly TrendPanel occupancyTrend;

        public ZoneCard(Transform canvas, Action close, Action back, Action camera, Action<bool> showPeople)
        {
            RoundedBox panel = ZoneTheme.Box(canvas, "ZoneCard", 0, 0, Width, Height, ZoneTheme.Panel, 14, true);
            panel.raycastTarget = true;
            Root = panel.rectTransform;
            Root.anchorMin = Root.anchorMax = Root.pivot = new Vector2(1f, 1f);
            Root.anchoredPosition = new Vector2(-18f, -18f);

            backButton = IconButton(Root, "Back", IconKind.Back, 10, 15, () => back(), out _);
            title = ZoneTheme.Label(Root, "", Pad, 16, 270, 28, 19, ZoneTheme.Ink, true);
            statusDot = ZoneTheme.Dot(Root, Pad, 50, 7, ZoneTheme.Green);
            subtitle = ZoneTheme.Label(Root, "", Pad + 14, 44, 280, 18, 12, ZoneTheme.Muted);
            stateBadge = ZoneTheme.Label(Root, "", Width - 204, 20, 118, 20, 11, ZoneTheme.Green, true,
                TextAnchor.MiddleRight);
            IconButton(Root, "CctvFeed", IconKind.Camera, Width - 78, 14, () => camera(), out cameraIcon);
            IconButton(Root, "Close", IconKind.Close, Width - 42, 14, () => close(), out _);

            string[] tabNames = { "Overview", "People" };
            for (int i = 0; i < tabNames.Length; i++)
            {
                bool isPeople = i == 1;
                tabs[i] = new TextTab(Root, tabNames[i], Pad - 8 + i * 86, 72, 82, 30, 13,
                    () => showPeople(isPeople));
            }

            ZoneTheme.Divider(Root, 1, 101, Width - 2);

            overview = ZoneTheme.Rect(Root, "Overview", Pad, BodyTop, Inner, Height - BodyTop);
            machine = ZoneTheme.Rect(Root, "Machine", Pad, BodyTop, Inner, Height - BodyTop);
            people = ZoneTheme.Rect(Root, "People", Pad, BodyTop, Inner, Height - BodyTop);

            overviewGroup = overview.gameObject.AddComponent<CanvasGroup>();
            machineGroup = machine.gameObject.AddComponent<CanvasGroup>();
            peopleGroup = people.gameObject.AddComponent<CanvasGroup>();
            waiting = ZoneTheme.Label(Root,
                "No data yet.\n\nStart the simulator:\nTools\\CncSimulator\\start-simulator.cmd",
                Pad, 300, Inner, 120, 14, ZoneTheme.Muted, false, TextAnchor.MiddleCenter);

            // Overview: the headline figure first, then states, readings, target, alerts and trend.
            rateTitle = ZoneTheme.Label(overview, "", 0, 0, 240, 18, 12, ZoneTheme.Muted);
            rate = ZoneTheme.Label(overview, "", 0, 20, 200, 44, 36, ZoneTheme.Ink, true);
            rateDelta = ZoneTheme.Label(overview, "", Inner - 120, 0, 120, 18, 12, ZoneTheme.Green, true,
                TextAnchor.MiddleRight);
            spark = ZoneTheme.Rect(overview, "Spark", Inner - 120, 28, 120, 32).gameObject.AddComponent<LineGraph>();
            spark.color = ZoneTheme.Blue;
            spark.raycastTarget = false;

            // Availability, performance, quality and the output rate, shown under OEE.
            zoneShares = ZoneTheme.Rect(overview, "Shares", 0, 74, Inner, ZoneOeeHeight);
            zoneFigures = new Shares(zoneShares, 0, 0, Inner / 3f);
            ZoneTheme.Divider(zoneShares, 0, 52, Inner);
            rateLine = ZoneTheme.Label(zoneShares, "", 0, 62, Inner, 18, 12, ZoneTheme.Muted);

            // Everything from here down moves to make room for it.
            lower = ZoneTheme.Rect(overview, "Lower", 0, 0, Inner, 370);
            ZoneTheme.Divider(lower, 0, 78, Inner);
            float column = Inner / strip.Length;
            for (int i = 0; i < strip.Length; i++)
            {
                float x = i * column;
                strip[i] = new Tile
                {
                    Value = ZoneTheme.Label(lower, "", x, 90, column, 26, 20, ZoneTheme.Ink, true),
                    Label = ZoneTheme.Label(lower, "", x, 118, column - 11, 16, 11, ZoneTheme.Muted),
                    Dot = ZoneTheme.Dot(lower, x, 123, 6, ZoneTheme.Green)
                };
            }

            ZoneTheme.Divider(lower, 0, 148, Inner);
            float third = Inner / 3f;
            for (int i = 0; i < tiles.Length; i++)
            {
                tiles[i] = new Tile
                {
                    Label = ZoneTheme.Label(lower, "", i * third, 160, third, 16, 11, ZoneTheme.Muted),
                    Value = ZoneTheme.Label(lower, "", i * third, 178, third, 26, 19, ZoneTheme.Ink, true)
                };
            }

            ZoneTheme.Divider(lower, 0, 216, Inner);
            progressTitle = ZoneTheme.Label(lower, "", 0, 228, 170, 18, 12, ZoneTheme.Muted);
            progressText = ZoneTheme.Label(lower, "", 130, 228, Inner - 130, 18, 12, ZoneTheme.Ink, false,
                TextAnchor.MiddleRight);
            progressFill = ZoneTheme.Bar(lower, 0, 254, Inner, ZoneTheme.Blue);

            zoneAlerts = MakeAlerts(lower, 270);
            zoneTrend = new TrendPanel(overview, 376, Inner, 290, 5);

            // Single machine, OEE first.
            unitShares = ZoneTheme.Rect(machine, "Shares", 0, 0, Inner, UnitOeeHeight);
            ZoneTheme.Label(unitShares, "OEE", 0, 0, 80, 16, 11, ZoneTheme.Muted);
            unitOee = ZoneTheme.Label(unitShares, "", 0, 16, 90, 30, 26, ZoneTheme.Ink, true);
            unitFigures = new Shares(unitShares, 94, 0, (Inner - 94f) / 3f);
            ZoneTheme.Divider(unitShares, 0, 52, Inner);
            unitBody = ZoneTheme.Rect(machine, "Body", 0, 0, Inner, 420);
            jobHeading = ZoneTheme.Label(unitBody, "", 0, 0, 200, 16, 11, ZoneTheme.Muted);
            jobName = ZoneTheme.Label(unitBody, "", 0, 18, 220, 26, 18, ZoneTheme.Ink, true);
            jobDetail = ZoneTheme.Label(unitBody, "", 0, 45, Inner, 16, 12, ZoneTheme.Muted);
            jobRemaining = ZoneTheme.Label(unitBody, "", Inner - 150, 20, 150, 22, 12, ZoneTheme.Blue, true,
                TextAnchor.MiddleRight);
            jobFill = ZoneTheme.Bar(unitBody, 0, 70, Inner, ZoneTheme.Blue);

            for (int i = 0; i < pages.Length; i++)
            {
                int index = i;
                pages[i] = new TextTab(unitBody, "", -8 + i * 98, 86, 94, 28, 12, () =>
                {
                    page = index;
                    DrawPage();
                });
            }

            ZoneTheme.Divider(unitBody, 0, 113, Inner);
            for (int row = 0; row < rows.Length; row++)
            {
                float y = 124 + row * 64;
                rowTitles[row] = ZoneTheme.Label(unitBody, "", 0, y, Inner, 16, 11, ZoneTheme.Ink, true);
                rows[row] = new Tile[4];
                for (int i = 0; i < rows[row].Length; i++)
                {
                    RectTransform box = ZoneTheme.Rect(unitBody, "Value", 0, y + 19, 90, 40);
                    rows[row][i] = new Tile
                    {
                        Box = box,
                        Label = ZoneTheme.Label(box, "", 0, 0, 90, 15, 11, ZoneTheme.Muted),
                        Value = ZoneTheme.Label(box, "", 0, 17, 90, 22, 16, ZoneTheme.Ink, true)
                    };
                }
            }

            unitAlerts = MakeAlerts(unitBody, 318);
            unitTrend = new TrendPanel(machine, 424, Inner, 242, 5);

            // People.
            ZoneTheme.Label(people, "People in zone", 0, 0, 200, 18, 12, ZoneTheme.Muted);
            occupancy = ZoneTheme.Label(people, "", 0, 20, Inner, 44, 36, ZoneTheme.Ink, true);
            occupancyFill = ZoneTheme.Bar(people, 0, 74, Inner, ZoneTheme.Blue);

            ZoneTheme.Divider(people, 0, 92, Inner);
            string[] summaryNames = { "Entries this shift", "Peak occupancy", "Peak hour" };
            var summaries = new TMP_Text[3];
            for (int i = 0; i < summaries.Length; i++)
            {
                ZoneTheme.Label(people, summaryNames[i], i * third, 104, third, 16, 11, ZoneTheme.Muted);
                summaries[i] = ZoneTheme.Label(people, "", i * third, 122, third, 26, i == 2 ? 15 : 19,
                    ZoneTheme.Ink, true);
            }

            entries = summaries[0];
            peakOccupancy = summaries[1];
            peakHour = summaries[2];

            ZoneTheme.Divider(people, 0, 160, Inner);
            ZoneTheme.Label(people, "Footfall by hour", 0, 172, 220, 22, 13, ZoneTheme.Ink, true);
            float step = Inner / bars.Length;
            for (int i = 0; i < bars.Length; i++)
            {
                float x = i * step;
                bars[i] = ZoneTheme.Box(people, "Bar", x + (step - 18) * 0.5f, 340, 18, 1, ZoneTheme.Blue, 3);
                barValues[i] = ZoneTheme.Label(people, "", x, 200, step, 16, 11, ZoneTheme.Muted, false,
                    TextAnchor.MiddleCenter);
                barLabels[i] = ZoneTheme.Label(people, "", x, 346, step, 16, 11, ZoneTheme.Muted, false,
                    TextAnchor.MiddleCenter);
            }

            occupancyTrend = new TrendPanel(people, 388, Inner, 278, 1);
        }

        public bool CameraActive
        {
            set => cameraIcon.color = value ? ZoneTheme.Blue : ZoneTheme.Muted;
        }

        /// <summary>Before any data has arrived there is nothing to show but how to get some.</summary>
        public void ShowWaiting(string titleText, string subtitleText)
        {
            Header(titleText, subtitleText, ZoneTheme.Grey, false, false);
            overview.gameObject.SetActive(false);
            waiting.gameObject.SetActive(true);
        }

        /// <summary>Greys the values and turns the status line red while the feed is silent.</summary>
        public bool Stale
        {
            set
            {
                overviewGroup.alpha = machineGroup.alpha = peopleGroup.alpha = value ? 0.45f : 1f;
                subtitle.color = value ? ZoneTheme.Red : ZoneTheme.Muted;
                if (value) statusDot.color = ZoneTheme.Grey;
            }
        }

        public void ShowZone(ZoneSnapshot data)
        {
            Header(data.Title, data.Subtitle, data.StatusColor, false, false);
            for (int i = 0; i < strip.Length; i++) strip[i].Set(data.Strip[i], 11);
            SpaceStrip();
            if (data.Oee is Effectiveness oee) ShowZoneOee(data, oee);
            else ShowHeadline(data.Headline.Label, data.Headline.Value, data.Headline.Unit, data.HeadlineDelta,
                data.HeadlineDeltaColor, data.Spark, 0.9f);
            bool leads = data.Oee.HasValue;
            zoneShares.gameObject.SetActive(leads);
            float room = leads ? ZoneOeeHeight : 0f;
            MoveDown(lower, room);
            zoneTrend.Place(376f + room, 290f - room);
            for (int i = 0; i < tiles.Length; i++) tiles[i].Set(data.Tiles[i], 11);
            progressTitle.text = data.ProgressTitle;
            progressText.text = data.ProgressText;
            ZoneTheme.SetBar(progressFill, Inner, data.Progress);
            zoneAlerts.Set(data.Alerts);
            zoneTrend.Show(data.Trends);
        }

        private void ShowZoneOee(ZoneSnapshot data, Effectiveness oee)
        {
            float change = data.OeeChange;
            bool steady = Mathf.Abs(change) < 0.05f;
            float[] history = data.Trends[0].LastHour.Values.ToArray();
            ShowHeadline("OEE this shift", oee.Oee.ToString("0.0"), "%",
                steady ? "No change" : $"{(change > 0f ? "▲ +" : "▼ ")}{change:0.0} pts",
                steady ? ZoneTheme.Muted : change > 0f ? ZoneTheme.Green : ZoneTheme.Red, history, 0.97f);
            zoneFigures.Set(oee);
            Color tone = data.HeadlineDeltaColor;
            rateLine.text = $"{data.Headline.Label}   <color=#ECEEF1>{data.Headline.Value} {data.Headline.Unit}</color>" +
                            $"   <color=#{ColorUtility.ToHtmlStringRGB(tone)}>{data.HeadlineDelta}</color>";
        }

        private void ShowHeadline(string name, string value, string unit, string delta, Color deltaColor,
            IReadOnlyList<float> history, float floor)
        {
            rateTitle.text = name;
            rate.text = $"{value} <size=13><color=#8B929C>{unit}</color></size>";
            rateDelta.text = delta;
            rateDelta.color = deltaColor;
            float low = float.MaxValue, high = 0f;
            foreach (float point in history)
            {
                low = Mathf.Min(low, point);
                high = Mathf.Max(high, point);
            }

            spark.Show(history, low * floor, high, false);
        }

        private static void MoveDown(RectTransform rect, float y) =>
            rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, -y);

        // Columns are as wide as their words, with the room left over shared between them.
        private void SpaceStrip()
        {
            var widths = new float[strip.Length];
            float used = 0f;
            for (int i = 0; i < strip.Length; i++)
            {
                Tile tile = strip[i];
                float dot = tile.Dot.gameObject.activeSelf ? 11f : 0f;
                widths[i] = Mathf.Max(tile.Value.preferredWidth, tile.Label.preferredWidth + dot);
                used += widths[i];
            }

            float gap = (Inner - used) / (strip.Length - 1);
            float x = 0f;
            for (int i = 0; i < strip.Length; i++)
            {
                Tile tile = strip[i];
                MoveTo(tile.Value.rectTransform, x);
                MoveTo(tile.Dot.rectTransform, x);
                MoveTo(tile.Label.rectTransform, x + (tile.Dot.gameObject.activeSelf ? 11f : 0f));
                x += widths[i] + gap;
            }
        }

        private static void MoveTo(RectTransform rect, float x) =>
            rect.anchoredPosition = new Vector2(x, rect.anchoredPosition.y);

        public void ShowUnit(UnitSnapshot data, string subtitleText)
        {
            Header(data.Title, subtitleText, data.StateColor, true, false);
            stateBadge.text = data.State;
            stateBadge.color = data.StateColor;
            unitShares.gameObject.SetActive(data.Oee.HasValue);
            if (data.Oee is Effectiveness oee)
            {
                unitOee.text = $"{oee.Oee:0}<size=13><color=#8B929C> %</color></size>";
                unitFigures.Set(oee);
            }

            float room = data.Oee.HasValue ? UnitOeeHeight : 0f;
            MoveDown(unitBody, room);
            unitTrend.Place(424f + room, 242f - room);
            jobHeading.text = data.JobHeading;
            jobName.text = data.JobName;
            jobDetail.text = data.JobDetail;
            jobRemaining.text = data.JobRemaining;
            jobRemaining.color = data.JobColor;
            jobFill.color = data.JobColor;
            ZoneTheme.SetBar(jobFill, Inner, data.JobProgress);
            shownUnit = data;
            DrawPage();
            unitAlerts.Set(data.Alerts);
            unitTrend.Show(data.Trends);
        }

        private void DrawPage()
        {
            for (int i = 0; i < pages.Length; i++) pages[i].Active = i == page;
            if (shownUnit == null) return;
            for (int i = 0; i < pages.Length; i++) pages[i].Text = shownUnit.PageNames[i];
            UnitPage data = shownUnit.Pages[page];
            for (int row = 0; row < rows.Length; row++)
            {
                rowTitles[row].text = data.RowTitles[row];
                Stat[] values = data.Rows[row];
                // Three columns as a rule; a pair gets half the card each, for longer readings.
                float width = Inner / (values.Length == 1 ? 3 : values.Length);
                for (int i = 0; i < rows[row].Length; i++)
                {
                    Tile tile = rows[row][i];
                    bool used = i < values.Length;
                    tile.Box.gameObject.SetActive(used);
                    if (!used) continue;
                    tile.Box.anchoredPosition = new Vector2(i * width, tile.Box.anchoredPosition.y);
                    tile.Set(values[i], 11);
                }
            }
        }

        public void ShowPeople(PeopleSnapshot data, string titleText, string subtitleText, Color status)
        {
            Header(titleText, subtitleText, status, false, true);
            occupancy.text = $"{data.Occupancy} <size=13><color=#8B929C>of {data.Capacity} capacity</color></size>";
            ZoneTheme.SetBar(occupancyFill, Inner, data.Occupancy / (float)data.Capacity);
            entries.text = data.ShiftEntries.ToString();
            peakOccupancy.text = data.PeakOccupancy.ToString();
            peakHour.text = data.PeakHour;

            float highest = 1f;
            foreach (float value in data.EntriesByHour.Values) highest = Mathf.Max(highest, value);
            for (int i = 0; i < bars.Length; i++)
            {
                float value = data.EntriesByHour.Values[i];
                float height = Mathf.Max(2f, 118f * value / highest);
                RectTransform bar = bars[i].rectTransform;
                bar.anchoredPosition = new Vector2(bar.anchoredPosition.x, -(340f - height));
                bar.sizeDelta = new Vector2(bar.sizeDelta.x, height);
                bars[i].color = i == data.CurrentHourIndex ? ZoneTheme.Teal
                    : i < data.CurrentHourIndex ? ZoneTheme.Blue : ZoneTheme.Edge;
                bars[i].SetVerticesDirty();
                barValues[i].text = i <= data.CurrentHourIndex ? value.ToString("0") : "";
                barValues[i].rectTransform.anchoredPosition =
                    new Vector2(barValues[i].rectTransform.anchoredPosition.x, -(322f - height));
                barLabels[i].text = data.EntriesByHour.Labels[i] + ":00";
            }

            occupancyTrend.Show(new[] { data.Occupancies });
        }

        private void Header(string titleText, string subtitleText, Color status, bool unitView, bool peopleView)
        {
            title.text = titleText;
            title.rectTransform.anchoredPosition = new Vector2(unitView ? 46f : Pad, -16f);
            waiting.gameObject.SetActive(false);
            subtitle.text = subtitleText;
            statusDot.color = status;
            backButton.gameObject.SetActive(unitView);
            stateBadge.gameObject.SetActive(unitView);
            overview.gameObject.SetActive(!unitView && !peopleView);
            machine.gameObject.SetActive(unitView);
            people.gameObject.SetActive(peopleView);
            tabs[0].Active = !peopleView;
            tabs[1].Active = peopleView;
        }

        private static RoundedBox IconButton(Transform parent, string name, IconKind kind, float x, float y,
            UnityEngine.Events.UnityAction action, out ZoneIcon icon)
        {
            RoundedBox box = ZoneTheme.Ghost(parent, name, x, y, 30, 30, action);
            icon = ZoneTheme.Icon(box.transform, kind, 8, 8, 14, ZoneTheme.Muted);
            return box;
        }

        private static AlertList MakeAlerts(Transform parent, float y)
        {
            ZoneTheme.Divider(parent, 0, y, Inner);
            var list = new AlertList
            {
                Heading = ZoneTheme.Label(parent, "", 0, y + 12, 260, 20, 13, ZoneTheme.Ink, true)
            };
            for (int i = 0; i < AlertRows; i++)
            {
                float rowY = y + 38 + i * 22;
                list.Dots[i] = ZoneTheme.Dot(parent, 0, rowY + 7, 6, ZoneTheme.Green);
                list.Texts[i] = ZoneTheme.Label(parent, "", 16, rowY, Inner - 16, 20, 12, ZoneTheme.Ink);
                list.Texts[i].overflowMode = TextOverflowModes.Ellipsis;
                list.Times[i] = ZoneTheme.Label(parent, "", Inner - 40, rowY, 40, 20, 11, ZoneTheme.Muted, false,
                    TextAnchor.MiddleRight);
            }

            ZoneTheme.Divider(parent, 0, y + 94, Inner);
            return list;
        }
    }
}
