using System;
using TMPro;
using UnityEngine;

namespace FactoryZones
{
    /// <summary>The What-if screen: a strip saying this is not live, the switches, and the outcome.</summary>
    internal sealed class WhatIfPanel
    {
        public const float SwitchesWidth = 264f;
        public const float ResultsWidth = ZoneCard.Width;
        private const float Pad = 20f;
        private const float Inner = ResultsWidth - 2f * Pad;
        private const float BannerWidth = 540f;
        // The room the Home and What-if buttons take at the top left.
        private const float ButtonsWidth = 238f;
        private const int Rows = 6;
        private const int EventRows = 3;

        public static readonly int[] Horizons = { 30, 120, 0 };

        /// <summary>A button that stays pressed or struck through.</summary>
        private sealed class Switch
        {
            private readonly RoundedBox box;
            private readonly TMP_Text label;
            private readonly string name;

            public Switch(Transform parent, string name, float x, float y, float width, Action click)
            {
                this.name = name;
                box = ZoneTheme.Box(parent, name, x, y, width, 28, ZoneTheme.Raised, 7, true);
                ZoneTheme.MakeButton(box, () => click());
                label = ZoneTheme.Label(box.transform, name, 0, 0, width, 28, 12, ZoneTheme.Ink, false,
                    TextAnchor.MiddleCenter);
            }

            public bool Off
            {
                set => Paint(value ? ZoneTheme.Surface : ZoneTheme.Raised, value ? ZoneTheme.Red : ZoneTheme.Edge,
                    value ? ZoneTheme.Red : ZoneTheme.Ink, value ? $"<s>{name}</s>" : name);
            }

            public bool Chosen
            {
                set => Paint(value ? ZoneTheme.Violet : ZoneTheme.Raised, value ? ZoneTheme.Violet : ZoneTheme.Edge,
                    value ? ZoneTheme.Surface : ZoneTheme.Ink, name);
            }

            private void Paint(Color fill, Color edge, Color ink, string text)
            {
                box.color = fill;
                box.BorderColor = edge;
                box.SetVerticesDirty();
                label.color = ink;
                label.text = text;
            }
        }

        public readonly RectTransform Banner;
        private readonly RectTransform bannerPlace;
        public readonly RectTransform Switches;
        public readonly RectTransform Results;

        private readonly TMP_Text bannerText;
        private readonly Switch[] machines = new Switch[8];
        private readonly Switch[] cells = new Switch[4];
        private readonly Switch compressor;
        private readonly Switch[] horizons = new Switch[3];
        private readonly TMP_Text span;
        private readonly TMP_Text oee;
        private readonly TMP_Text change;
        private readonly TMP_Text noChange;
        private readonly TMP_Text[] factors = new TMP_Text[3];
        private readonly TMP_Text[] now = new TMP_Text[Rows];
        private readonly TMP_Text[] usual = new TMP_Text[Rows];
        private readonly TMP_Text[] events = new TMP_Text[EventRows];

        public WhatIfPanel(Transform canvas, Action<int> toggleMachine, Action<int> toggleCell,
            Action toggleCompressor, Action<int> pickHorizon, Action reset, Action exit)
        {
            // Held in a place of its own, which Fit moves, while the strip itself slides in and out inside it.
            bannerPlace = ZoneTheme.Rect(canvas, "WhatIfBannerPlace", ButtonsWidth, 18, BannerWidth, 44);
            RoundedBox banner = ZoneTheme.Box(bannerPlace, "WhatIfBanner", 0, 0, BannerWidth, 44, ZoneTheme.Panel, 10,
                true);
            banner.raycastTarget = true;
            Banner = banner.rectTransform;
            ZoneTheme.Box(Banner, "Accent", 10, 41, BannerWidth - 20, 2, ZoneTheme.Violet, 1);
            ZoneTheme.Label(Banner, "What-if", 16, 8, 70, 28, 15, ZoneTheme.Violet, true);
            bannerText = ZoneTheme.Label(Banner, "", 92, 8, 320, 28, 12, ZoneTheme.Muted);
            var resetButton = ZoneTheme.Box(Banner, "Reset", BannerWidth - 172, 8, 62, 28, ZoneTheme.Raised, 7, true);
            ZoneTheme.Label(resetButton.transform, "Reset", 0, 0, 62, 28, 12, ZoneTheme.Ink, false,
                TextAnchor.MiddleCenter);
            ZoneTheme.MakeButton(resetButton, () => reset());
            var exitButton = ZoneTheme.Box(Banner, "Exit", BannerWidth - 104, 8, 92, 28, ZoneTheme.Raised, 7, true);
            ZoneTheme.Label(exitButton.transform, "Exit to live", 0, 0, 92, 28, 12, ZoneTheme.Ink, true,
                TextAnchor.MiddleCenter);
            ZoneTheme.MakeButton(exitButton, () => exit());

            RoundedBox left = ZoneTheme.Box(canvas, "WhatIfSwitches", 18, 64, SwitchesWidth, 326, ZoneTheme.Panel, 12,
                true);
            left.raycastTarget = true;
            Switches = left.rectTransform;
            const float Width = SwitchesWidth - 32f;
            const float Gap = 5f;
            float cell = (Width - 3f * Gap) / 4f;
            ZoneTheme.Label(Switches, "Switch off", 16, 12, 200, 22, 16, ZoneTheme.Ink, true);
            ZoneTheme.Label(Switches, "CNC machines", 16, 42, 200, 18, 11, ZoneTheme.Muted);
            for (int i = 0; i < machines.Length; i++)
            {
                int index = i;
                machines[i] = new Switch(Switches, $"{i + 1:00}", 16 + i % 4 * (cell + Gap), 62 + i / 4 * 33, cell,
                    () => toggleMachine(index));
            }

            ZoneTheme.Label(Switches, "Assembly cells", 16, 132, 200, 18, 11, ZoneTheme.Muted);
            for (int i = 0; i < cells.Length; i++)
            {
                int index = i;
                cells[i] = new Switch(Switches, $"A{i + 1}", 16 + i * (cell + Gap), 152, cell, () => toggleCell(index));
            }

            ZoneTheme.Label(Switches, "Utilities", 16, 190, 200, 18, 11, ZoneTheme.Muted);
            compressor = new Switch(Switches, "Air compressor", 16, 210, Width, toggleCompressor);

            ZoneTheme.Divider(Switches, 1, 254, SwitchesWidth - 2);
            ZoneTheme.Label(Switches, "Look ahead", 16, 264, 200, 18, 11, ZoneTheme.Muted);
            string[] names = { "30 min", "2 hours", "Shift end" };
            float third = (Width - 2f * Gap) / 3f;
            for (int i = 0; i < horizons.Length; i++)
            {
                int index = i;
                horizons[i] = new Switch(Switches, names[i], 16 + i * (third + Gap), 284, third,
                    () => pickHorizon(Horizons[index]));
            }

            RoundedBox right = ZoneTheme.Box(canvas, "WhatIfResults", 0, 0, ResultsWidth, 600, ZoneTheme.Panel, 14, true);
            right.raycastTarget = true;
            Results = right.rectTransform;
            Results.anchorMin = Results.anchorMax = Results.pivot = new Vector2(1f, 1f);
            Results.anchoredPosition = new Vector2(-18f, -18f);

            span = ZoneTheme.Label(Results, "", Pad, 16, Inner, 18, 12, ZoneTheme.Muted);
            oee = ZoneTheme.Label(Results, "", Pad, 36, 170, 48, 40, ZoneTheme.Ink, true);
            change = ZoneTheme.Label(Results, "", Pad + 160, 46, Inner - 160, 28, 17, ZoneTheme.Red, true);
            noChange = ZoneTheme.Label(Results, "", Pad, 86, Inner, 18, 12, ZoneTheme.Muted);
            string[] parts = { "Availability", "Performance", "Quality" };
            float part = Inner / 3f;
            for (int i = 0; i < parts.Length; i++)
            {
                ZoneTheme.Label(Results, parts[i], Pad + i * part, 112, part, 16, 11, ZoneTheme.Muted);
                factors[i] = ZoneTheme.Label(Results, "", Pad + i * part, 130, part, 24, 17, ZoneTheme.Ink, true);
            }

            ZoneTheme.Divider(Results, 1, 168, ResultsWidth - 2);
            ZoneTheme.Label(Results, "Down the line", Pad, 178, 160, 20, 13, ZoneTheme.Ink, true);
            ZoneTheme.Label(Results, "What-if", Inner - 150, 178, 80, 20, 11, ZoneTheme.Violet, true,
                TextAnchor.MiddleRight);
            ZoneTheme.Label(Results, "No change", Inner - 60, 178, 80, 20, 11, ZoneTheme.Muted, false,
                TextAnchor.MiddleRight);
            string[] rows =
            {
                "CNC parts in stock", "Units assembled", "Units inspected", "Cartons packed", "Pallets loaded",
                "Average power, kW"
            };
            for (int i = 0; i < Rows; i++)
            {
                float y = 204 + i * 26;
                ZoneTheme.Label(Results, rows[i], Pad, y, 180, 24, 12, ZoneTheme.Ink);
                now[i] = ZoneTheme.Label(Results, "", Inner - 150, y, 80, 24, 13, ZoneTheme.Ink, true,
                    TextAnchor.MiddleRight);
                usual[i] = ZoneTheme.Label(Results, "", Inner - 60, y, 80, 24, 12, ZoneTheme.Muted, false,
                    TextAnchor.MiddleRight);
            }

            ZoneTheme.Divider(Results, 1, 370, ResultsWidth - 2);
            ZoneTheme.Label(Results, "First to be affected", Pad, 382, 200, 20, 13, ZoneTheme.Ink, true);
            for (int i = 0; i < EventRows; i++)
                events[i] = ZoneTheme.Label(Results, "", Pad, 408 + i * 22, Inner, 20, 12, ZoneTheme.Ink);
            right.rectTransform.sizeDelta = new Vector2(ResultsWidth, 408 + EventRows * 22 + 14);
        }

        public void ShowSwitches(bool[] offMachines, bool[] offCells, bool offCompressor, int horizon)
        {
            for (int i = 0; i < machines.Length; i++) machines[i].Off = offMachines[i];
            for (int i = 0; i < cells.Length; i++) cells[i].Off = offCells[i];
            compressor.Off = offCompressor;
            for (int i = 0; i < horizons.Length; i++) horizons[i].Chosen = Horizons[i] == horizon;
        }

        public void ShowStart(string text) => bannerText.text = text;

        /// <summary>
        /// Keeps the strip at the top, between the buttons and the results. A window too narrow for that
        /// gets it along the bottom instead, where it can stay readable.
        /// </summary>
        public void Fit(Vector2 canvas)
        {
            float room = canvas.x - ButtonsWidth - ResultsWidth - 30f;
            bool top = room >= BannerWidth * 0.85f;
            float scale = Mathf.Min(1f, (top ? room : canvas.x - 36f) / BannerWidth);
            bannerPlace.localScale = new Vector3(scale, scale, 1f);
            bannerPlace.anchoredPosition = top
                ? new Vector2(ButtonsWidth + (room - BannerWidth * scale) * 0.5f, -18f)
                : new Vector2((canvas.x - BannerWidth * scale) * 0.5f, 62f - canvas.y);
        }

        /// <summary>Nothing to show yet, or no answer: says why in place of the figures.</summary>
        public void ShowNote(string first, string second)
        {
            span.text = "Factory OEE";
            oee.text = "–";
            change.text = noChange.text = "";
            foreach (TMP_Text value in factors) value.text = "–";
            for (int i = 0; i < Rows; i++) now[i].text = usual[i].text = "–";
            events[0].text = first;
            events[1].text = second;
            events[2].text = "";
        }

        /// <param name="switched">Whether anything is switched off.</param>
        public void Show(WhatIfAnswer answer, bool switched)
        {
            WhatIfFigures what = answer.what, usually = answer.@base;
            int hours = answer.minutes / 60, minutes = answer.minutes % 60;
            string length = hours == 0 ? $"{minutes} min" : minutes == 0 ? $"{hours} h" : $"{hours} h {minutes} min";
            span.text = $"Factory OEE over the next {length}";
            oee.text = $"{what.oee:0.0}<size=16><color=#8B929C> %</color></size>";
            float difference = what.oee - usually.oee;
            change.text = !switched ? "" : Mathf.Abs(difference) < 0.05f ? "No change"
                : $"{(difference > 0f ? "+" : "")}{difference:0.0} pts";
            change.color = difference < -0.05f ? ZoneTheme.Red : ZoneTheme.Muted;
            noChange.text = $"No change: {usually.oee:0.0} %";
            float[] shares = { what.availability, what.performance, what.quality };
            for (int i = 0; i < factors.Length; i++)
                factors[i].text = $"{shares[i]:0}<size=11><color=#8B929C> %</color></size>";

            int[] after = { what.parts, what.units, what.inspected, what.packed, what.loaded, what.power };
            int[] before =
                { usually.parts, usually.units, usually.inspected, usually.packed, usually.loaded, usually.power };
            for (int i = 0; i < Rows; i++)
            {
                now[i].text = after[i].ToString("N0");
                usual[i].text = before[i].ToString("N0");
                // Less of anything is a loss, except power, which is only reported.
                now[i].color = i < Rows - 1 && after[i] < before[i] ? ZoneTheme.Amber : ZoneTheme.Ink;
            }

            for (int i = 0; i < EventRows; i++)
                events[i].text = i < answer.events.Length ? answer.events[i] : "";
            if (answer.events.Length > 0) return;
            events[0].text = !switched ? "Nothing is switched off."
                : what.oee < usually.oee - 0.05f ? "Output drops as soon as it is switched off."
                : "No effect in this time.";
            events[1].text = switched ? "Nothing further down the line has run short." : "";
        }
    }
}
