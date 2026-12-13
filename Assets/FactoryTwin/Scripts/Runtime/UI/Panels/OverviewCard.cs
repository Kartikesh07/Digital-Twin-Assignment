using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FactoryZones
{
    /// <summary>The factory overview shown with the roof on: a Site tab and a Production tab.</summary>
    internal sealed class OverviewCard
    {
        private const float Width = ZoneCard.Width;
        private const float Height = 796f;
        private const float Pad = 20f;
        private const float Inner = Width - 2f * Pad;
        private const float BodyTop = 198f;
        private const int AlertRows = 3;

        private sealed class AlertList
        {
            public TMP_Text Heading;
            public readonly TMP_Text[] Texts = new TMP_Text[AlertRows];
            public readonly RoundedBox[] Dots = new RoundedBox[AlertRows];

            public void Set(IReadOnlyList<Alert> alerts)
            {
                Heading.text = alerts.Count == 0 ? "Needs attention"
                    : $"Needs attention  <color=#8B929C>{alerts.Count}</color>";
                for (int i = 0; i < AlertRows; i++)
                {
                    bool used = i < alerts.Count;
                    Dots[i].gameObject.SetActive(used || i == 0);
                    Dots[i].color = used ? alerts[i].Color : ZoneTheme.Green;
                    Texts[i].text = used ? alerts[i].Text : i == 0 ? "Nothing right now" : "";
                }
            }
        }

        public readonly RectTransform Root;

        private readonly TMP_Text oee;
        private readonly TMP_Text[] factors = new TMP_Text[3];

        private readonly RoundedBox statusDot;
        private readonly TMP_Text subtitle;
        private readonly TextTab[] tabs = new TextTab[2];
        private readonly RectTransform site;
        private readonly RectTransform production;
        private int tab;

        private readonly ZoneIcon weatherIcon;
        private readonly TMP_Text weatherTemperature;
        private readonly TMP_Text weatherText;
        private readonly TMP_Text weatherDetail;
        private readonly TMP_Text weatherSource;
        private readonly TMP_Text[] environment = new TMP_Text[4];
        private readonly TMP_Text people;
        private readonly TMP_Text footfall;
        private readonly RoundedBox occupancyFill;
        private readonly RoundedBox[] footfallBars = new RoundedBox[8];
        private readonly TMP_Text[] footfallValues = new TMP_Text[8];
        private readonly AlertList siteAlerts;

        private readonly TMP_Text[] headline = new TMP_Text[2];
        private readonly TMP_Text progressText;
        private readonly RoundedBox progressFill;
        private readonly DonutGraph donut;
        private readonly TMP_Text donutTotal;
        private readonly TMP_Text[] legend = new TMP_Text[4];
        private readonly RoundedBox[] outputBars = new RoundedBox[5];
        private readonly TMP_Text[] outputValues = new TMP_Text[5];
        private readonly AlertList productionAlerts;

        public OverviewCard(Transform canvas, Action close)
        {
            RoundedBox panel = ZoneTheme.Box(canvas, "OverviewCard", 0, 0, Width, Height, ZoneTheme.Panel, 14, true);
            panel.raycastTarget = true;
            Root = panel.rectTransform;
            Root.anchorMin = Root.anchorMax = Root.pivot = new Vector2(1f, 1f);
            Root.anchoredPosition = new Vector2(-18f, -18f);

            ZoneTheme.Label(Root, "Factory overview", Pad, 16, 270, 28, 19, ZoneTheme.Ink, true);
            statusDot = ZoneTheme.Dot(Root, Pad, 50, 7, ZoneTheme.Green);
            subtitle = ZoneTheme.Label(Root, "", Pad + 14, 44, 320, 18, 12, ZoneTheme.Muted);
            RoundedBox closeButton = ZoneTheme.Ghost(Root, "CloseOverview", Width - 42, 14, 30, 30, () => close());
            ZoneTheme.Icon(closeButton.transform, IconKind.Close, 8, 8, 14, ZoneTheme.Muted);

            // Factory OEE stays in view on both tabs.
            ZoneTheme.Divider(Root, 1, 70, Width - 2);
            ZoneTheme.Label(Root, "Factory OEE", Pad, 80, 120, 16, 12, ZoneTheme.Muted);
            oee = ZoneTheme.Label(Root, "", Pad, 98, 130, 46, 40, ZoneTheme.Ink, true);
            string[] parts = { "Availability", "Performance", "Quality" };
            const float PartsLeft = 148f;
            float part = (Width - Pad - PartsLeft) / 3f;
            for (int i = 0; i < parts.Length; i++)
            {
                ZoneTheme.Label(Root, parts[i], PartsLeft + i * part, 96, part, 16, 11, ZoneTheme.Muted);
                factors[i] = ZoneTheme.Label(Root, "", PartsLeft + i * part, 114, part, 26, 19, ZoneTheme.Ink, true);
            }

            ZoneTheme.Divider(Root, 1, 152, Width - 2);

            string[] names = { "Site", "Production" };
            for (int i = 0; i < names.Length; i++)
            {
                int index = i;
                tabs[i] = new TextTab(Root, names[i], Pad - 8 + i * 86, 156, 82, 30, 13, () => ShowTab(index));
            }

            ZoneTheme.Divider(Root, 1, 185, Width - 2);

            site = ZoneTheme.Rect(Root, "Site", Pad, BodyTop, Inner, Height - BodyTop);
            production = ZoneTheme.Rect(Root, "Production", Pad, BodyTop, Inner, Height - BodyTop);

            // Weather.
            ZoneTheme.Label(site, $"Weather in {WeatherService.Place}", 0, 0, 250, 18, 12, ZoneTheme.Muted);
            weatherTemperature = ZoneTheme.Label(site, "", 0, 20, 200, 44, 36, ZoneTheme.Ink, true);
            weatherIcon = ZoneTheme.Icon(site, IconKind.Cloud, Inner - 40, 8, 40, ZoneTheme.Amber);
            weatherText = ZoneTheme.Label(site, "", 0, 66, 160, 18, 12, ZoneTheme.Ink);
            weatherDetail = ZoneTheme.Label(site, "", Inner - 200, 66, 200, 18, 12, ZoneTheme.Muted, false,
                TextAnchor.MiddleRight);
            weatherSource = ZoneTheme.Label(site, "", 0, 88, Inner, 16, 10, ZoneTheme.Muted);

            // Indoor environment.
            ZoneTheme.Divider(site, 0, 112, Inner);
            string[] sensors = { "Indoor temp", "CO₂", "Lab temp", "Lab humidity" };
            float cell = Inner / 4f;
            for (int i = 0; i < environment.Length; i++)
            {
                ZoneTheme.Label(site, sensors[i], i * cell, 124, cell, 16, 11, ZoneTheme.Muted);
                environment[i] = ZoneTheme.Label(site, "", i * cell, 142, cell, 24, 17, ZoneTheme.Ink, true);
            }

            ZoneTheme.Divider(site, 0, 178, Inner);
            ZoneTheme.Label(site, "On site now", 0, 190, 150, 16, 11, ZoneTheme.Muted);
            people = ZoneTheme.Label(site, "", 0, 208, 170, 28, 22, ZoneTheme.Ink, true);
            ZoneTheme.Label(site, "Footfall today", Inner * 0.5f, 190, 150, 16, 11, ZoneTheme.Muted);
            footfall = ZoneTheme.Label(site, "", Inner * 0.5f, 208, 170, 28, 22, ZoneTheme.Ink, true);
            occupancyFill = ZoneTheme.Bar(site, 0, 244, Inner, ZoneTheme.Blue);

            ZoneTheme.Divider(site, 0, 262, Inner);
            ZoneTheme.Label(site, "Footfall by hour", 0, 274, 220, 22, 13, ZoneTheme.Ink, true);
            float step = Inner / footfallBars.Length;
            for (int i = 0; i < footfallBars.Length; i++)
            {
                float x = i * step;
                footfallBars[i] = ZoneTheme.Box(site, "Bar", x + (step - 18f) * 0.5f, 438, 18, 2, ZoneTheme.Blue, 3);
                footfallValues[i] = ZoneTheme.Label(site, "", x, 302, step, 16, 11, ZoneTheme.Muted, false,
                    TextAnchor.MiddleCenter);
                ZoneTheme.Label(site, $"{14 + i}:00", x, 444, step, 16, 11, ZoneTheme.Muted, false,
                    TextAnchor.MiddleCenter);
            }

            siteAlerts = MakeAlerts(site, 474);

            // Production: units made against the target, and the power it takes.
            ZoneTheme.Label(production, "Units made", 0, 0, 180, 18, 12, ZoneTheme.Muted);
            headline[0] = ZoneTheme.Label(production, "", 0, 18, 200, 36, 30, ZoneTheme.Ink, true);
            ZoneTheme.Label(production, "Power", Inner - 140, 0, 140, 18, 12, ZoneTheme.Muted, false,
                TextAnchor.MiddleRight);
            headline[1] = ZoneTheme.Label(production, "", Inner - 140, 22, 140, 28, 22, ZoneTheme.Ink, true,
                TextAnchor.MiddleRight);
            progressText = ZoneTheme.Label(production, "", 0, 56, Inner, 18, 12, ZoneTheme.Muted);
            progressFill = ZoneTheme.Bar(production, 0, 78, Inner, ZoneTheme.Blue);

            ZoneTheme.Divider(production, 0, 94, Inner);
            ZoneTheme.Label(production, "Machine status", 0, 106, 200, 22, 13, ZoneTheme.Ink, true);
            donut = ZoneTheme.Rect(production, "Ring", 8, 134, 96, 96).gameObject.AddComponent<DonutGraph>();
            donut.raycastTarget = false;
            donutTotal = ZoneTheme.Label(production, "", 8, 158, 96, 48, 20, ZoneTheme.Ink, true,
                TextAnchor.MiddleCenter);
            for (int i = 0; i < legend.Length; i++)
            {
                ZoneTheme.Dot(production, 146, 144 + i * 22, 7, StatusColors[i]);
                legend[i] = ZoneTheme.Label(production, "", 162, 138 + i * 22, 160, 20, 12, ZoneTheme.Ink);
            }

            ZoneTheme.Divider(production, 0, 242, Inner);
            ZoneTheme.Label(production, "Zone output  <size=11><color=#8B929C>per hour</color></size>", 0, 254, 240, 22,
                13, ZoneTheme.Ink, true);
            float column = Inner / outputBars.Length;
            for (int i = 0; i < outputBars.Length; i++)
            {
                float x = i * column;
                outputBars[i] = ZoneTheme.Box(production, "Bar", x + (column - 26f) * 0.5f, 392, 26, 2, ZoneTheme.Blue,
                    3);
                outputValues[i] = ZoneTheme.Label(production, "", x, 280, column, 16, 11, ZoneTheme.Muted, false,
                    TextAnchor.MiddleCenter);
                ZoneTheme.Label(production, OverviewData.OutputZones[i], x, 398, column, 16, 11, ZoneTheme.Muted, false,
                    TextAnchor.MiddleCenter);
            }

            productionAlerts = MakeAlerts(production, 424);
            ShowTab(0);
        }

        private static readonly Color[] StatusColors =
            { ZoneTheme.Green, ZoneTheme.Amber, ZoneTheme.Red, ZoneTheme.Grey };

        private void ShowTab(int index)
        {
            tab = index;
            site.gameObject.SetActive(tab == 0);
            production.gameObject.SetActive(tab == 1);
            for (int i = 0; i < tabs.Length; i++) tabs[i].Active = i == tab;
        }

        public void ShowWeather(WeatherService weather)
        {
            WeatherService.Current now = weather.Now;
            if (now == null)
            {
                weatherIcon.Kind = IconKind.Cloud;
                weatherIcon.color = ZoneTheme.Grey;
                weatherTemperature.text = "–";
                weatherText.text = weather.Failed ? "Weather unavailable" : "Loading weather…";
                weatherDetail.text = "";
                weatherSource.text = weather.Failed ? "Open-Meteo.com did not answer. Trying again."
                    : "Open-Meteo.com";
                return;
            }

            (string text, IconKind icon) = WeatherService.Describe(now.weather_code, now.is_day == 1);
            weatherIcon.Kind = icon;
            weatherIcon.color = icon == IconKind.Sun ? ZoneTheme.Amber : ZoneTheme.Blue;
            weatherTemperature.text = $"{now.temperature_2m:0.0}<size=14><color=#8B929C> °C</color></size>";
            weatherText.text = text;
            weatherDetail.text = $"Humidity {now.relative_humidity_2m:0}%  ·  Wind {now.wind_speed_10m:0} km/h";
            // No time of day here: the header shows the simulated shift clock, and two clocks would disagree.
            weatherSource.text = "Current conditions  ·  Weather data by Open-Meteo.com";
        }

        /// <param name="data">Null until the data feed has sent something.</param>
        public void Show(OverviewData data, IReadOnlyList<Alert> alerts, LinkState link, string linkText)
        {
            subtitle.text = linkText;
            subtitle.color = link == LinkState.NoSignal ? ZoneTheme.Red : ZoneTheme.Muted;
            statusDot.color = link != LinkState.Live ? ZoneTheme.Grey
                : alerts.Count == 0 ? ZoneTheme.Green
                : Has(alerts, ZoneTheme.Red) ? ZoneTheme.Red : ZoneTheme.Amber;
            siteAlerts.Set(alerts);
            productionAlerts.Set(alerts);
            if (data == null)
            {
                foreach (TMP_Text value in environment) value.text = "–";
                foreach (TMP_Text value in headline) value.text = "–";
                foreach (TMP_Text value in factors) value.text = "–";
                oee.text = "–";
                people.text = footfall.text = "–";
                progressText.text = "";
                ZoneTheme.SetBar(occupancyFill, Inner, 0f);
                ZoneTheme.SetBar(progressFill, Inner, 0f);
                return;
            }

            environment[0].text = $"{data.IndoorTemperature:0.0}<size=11> °C</size>";
            environment[1].text = $"{data.Co2}<size=11> ppm</size>";
            environment[2].text = $"{data.LabTemperature:0.0}<size=11> °C</size>";
            environment[3].text = $"{data.Humidity:0}<size=11> %</size>";
            people.text = $"{data.People} <size=13>of {OverviewData.Capacity}</size>";
            footfall.text = data.Footfall.ToString();
            ZoneTheme.SetBar(occupancyFill, Inner, (float)data.People / OverviewData.Capacity);

            float highest = 1f;
            foreach (int value in data.FootfallByHour) highest = Mathf.Max(highest, value);
            for (int i = 0; i < footfallBars.Length; i++)
            {
                int value = data.FootfallByHour[i];
                SetColumn(footfallBars[i], footfallValues[i], 438f, 110f * value / highest,
                    i <= data.CurrentHour ? value.ToString() : "");
                footfallBars[i].color = i == data.CurrentHour ? ZoneTheme.Teal
                    : i < data.CurrentHour ? ZoneTheme.Blue : ZoneTheme.Edge;
            }

            headline[0].text = data.Units.ToString("N0");
            headline[1].text = $"{data.Power:0} kW";
            oee.text = $"{data.Oee.Oee:0.0}<size=16><color=#8B929C> %</color></size>";
            float[] parts = { data.Oee.Availability, data.Oee.Performance, data.Oee.Quality };
            for (int i = 0; i < factors.Length; i++)
                factors[i].text = $"{parts[i]:0}<size=11><color=#8B929C> %</color></size>";
            float done = Mathf.Clamp01((float)data.Units / OverviewData.UnitTarget);
            progressText.text = $"{done * 100f:0}% of {OverviewData.UnitTarget:N0} target";
            ZoneTheme.SetBar(progressFill, Inner, done);

            int[] counts = { data.Running, data.Idle, data.Fault, data.Offline };
            string[] names = { "Running", "Idle", "Fault", "Offline" };
            var shares = new float[counts.Length];
            int total = 0;
            for (int i = 0; i < counts.Length; i++)
            {
                shares[i] = counts[i];
                total += counts[i];
                legend[i].text = $"{names[i]}  <color=#8B929C>{counts[i]}</color>";
            }

            donut.Show(shares, StatusColors);
            donutTotal.text = $"{total}\n<size=11><color=#8B929C>machines</color></size>";

            float best = 1f;
            foreach (float value in data.Output) best = Mathf.Max(best, value);
            for (int i = 0; i < outputBars.Length; i++)
                SetColumn(outputBars[i], outputValues[i], 392f, 90f * data.Output[i] / best,
                    data.Output[i].ToString("N0"));
        }

        private static bool Has(IReadOnlyList<Alert> alerts, Color color)
        {
            foreach (Alert alert in alerts)
                if (alert.Color == color) return true;
            return false;
        }

        // A bar standing on "floor" (measured downwards) with its value written above it.
        private static void SetColumn(RoundedBox bar, TMP_Text label, float floor, float height, string value)
        {
            height = Mathf.Max(2f, height);
            RectTransform rect = bar.rectTransform;
            rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, -(floor - height));
            rect.sizeDelta = new Vector2(rect.sizeDelta.x, height);
            bar.SetVerticesDirty();
            label.text = value;
            label.rectTransform.anchoredPosition =
                new Vector2(label.rectTransform.anchoredPosition.x, -(floor - height - 18f));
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
            }

            return list;
        }
    }
}
